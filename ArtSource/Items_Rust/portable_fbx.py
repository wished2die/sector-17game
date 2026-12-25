"""Remove Blender's machine-specific media filenames from a binary Autodesk FBX 7400/7500.
Edit only declared external texture paths; recalculate node offsets and standard footer padding.
No geometry, materials, transforms, UV, animation or connection property is re-encoded.
"""
import os
from pathlib import Path
import struct

MAGIC=b'Kaydara FBX Binary  \x00\x1a\x00'
FOOT=bytes.fromhex('fabcab09d0c8d466b176fb831cf7267e')
TAIL=bytes.fromhex('f85a8c6adef5d97eece90ce3758f290b')
PATH_KEYS={b'filename',b'relativefilename',b'path',b'relpath',b'url',b'relurl'}

def portable_bytes(source, model, textures):
    model,textures=Path(model),Path(textures)
    if not source.startswith(MAGIC): raise ValueError('Not a binary FBX')
    ver=struct.unpack_from('<I',source,23)[0]
    if ver not in (7400,7500):raise ValueError('Unsupported FBX version')
    fmt='<IIIB' if ver<7500 else '<QQQB'; head=struct.calcsize(fmt)
    names={f.name:f for f in textures.iterdir() if f.suffix.lower() in ('.png','.jpg')}
    dst=bytearray(source[:27]); changed=0
    def visit(a,limit):
        nonlocal changed
        end,n,sz,k=struct.unpack_from(fmt,source,a)
        if end==0:
            if source[a:a+head]!=bytes(head):raise ValueError('bad end marker')
            dst.extend(bytes(head));return a+head
        assert a+head+k+sz<=end<=limit
        tag=source[a+head:a+head+k];start=a+head+k
        props=source[start:start+sz]; relevant=tag.lower() in PATH_KEYS
        if tag==b'P' and props[:1]==b'S':
            z=struct.unpack_from('<I',props,1)[0];relevant=props[5:5+z].lower() in PATH_KEYS
        if relevant:
            rewritten=bytearray();p=0
            for _ in range(n):
                t=props[p:p+1];begin=p;p+=1
                if t in (b'S',b'R'):
                    size=struct.unpack_from('<I',props,p)[0];p+=4;value=props[p:p+size];p+=size
                    if t==b'S' and not b'\x00' in value:
                        original=value.decode('utf-8');leaf=original.replace('\\','/').rsplit('/',1)[-1]
                        if leaf in names:
                            rel=os.path.relpath(names[leaf],model.parent).replace('\\','/').encode('utf-8')
                            if rel!=value:
                                rewritten.extend(t+struct.pack('<I',len(rel))+rel);changed+=1;continue
                    rewritten.extend(props[begin:p])
                else:
                    p+= {b'C':1,b'Y':2,b'I':4,b'F':4,b'D':8,b'L':8}[t];rewritten.extend(props[begin:p])
            assert p==sz;props=rewritten
        offset=len(dst);dst.extend(bytes(head));dst.extend(tag);dst.extend(props)
        i=start+sz
        while i<end:i=visit(i,end)
        assert i==end
        struct.pack_into(fmt,dst,offset,len(dst),n,len(props),k);return end
    i=27
    while struct.unpack_from(fmt,source,i)[0]:i=visit(i,len(source))
    i=visit(i,len(source))
    if source[i:i+16]!=FOOT or source[-16:]!=TAIL:raise ValueError('unknown footer')
    trailer=source[i+20:]
    if len(trailer)<4+120+16 or not (1<=len(trailer)-140<=16) or any(trailer[:-140]) or struct.unpack_from('<I',trailer,len(trailer)-140)[0]!=ver:raise ValueError('invalid footer')
    dst.extend(FOOT+b'\x00'*4);dst.extend(bytes(16-len(dst)%16));dst.extend(struct.pack('<I',ver)+bytes(120)+TAIL)
    return bytes(dst),changed

def make_portable(model, textures):
    model=Path(model)
    original=model.read_bytes();data,changes=portable_bytes(original,model,textures)
    if changes:
        partial=model.with_suffix('.fbx.portable~')
        partial.write_bytes(data);os.replace(partial,model)
    return changes
