// Decode existing CC0 source only. Dependencies (not redistributed): three@0.180.0 Basis transcoder and meshoptimizer@0.22.0.
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib');
const MeshoptDecoder=require('../RustEnvironment048/Staging/ToolsCache/meshopt_decoder.js'),makeBasis=require('../RustEnvironment048/Staging/ToolsCache/basis_transcoder.js');
const root=__dirname,tab=Uint32Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?(0xedb88320^(c>>>1)):c>>>1;return c>>>0});
function chunk(k,bytes){const b=Buffer.alloc(12+bytes.length);b.writeUInt32BE(bytes.length,0);b.write(k,4,'ascii');bytes.copy(b,8);let c=0xffffffff;for(let j=4;j<8+bytes.length;j++)c=tab[(c^b[j])&255]^(c>>>8);b.writeUInt32BE((c^0xffffffff)>>>0,b.length-4);return b}
function png(w,h,rgba){let st=w*4,v=Buffer.alloc((st+1)*h);for(let y=0;y<h;y++){let d=y*(st+1),s=y*st;v[d++]=1;for(let x=0;x<st;x++)v[d+x]=(rgba[s+x]-(x>=4?rgba[s+x-4]:0))&255}let head=Buffer.alloc(13);head.writeUInt32BE(w);head.writeUInt32BE(h,4);head[8]=8;head[9]=6;return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',head),chunk('IDAT',zlib.deflateSync(v,{level:7})),chunk('IEND',Buffer.alloc(0))])}
(async()=>{
await MeshoptDecoder.ready;const basis=await makeBasis({wasmBinary:fs.readFileSync(path.join(root,'../RustEnvironment048/Staging/ToolsCache/basis_transcoder.wasm'))});basis.initializeBasis();
for(const id of ['diesel-locomotive','metro-train-car','rail-tank-wagon','flatbed-railcar'])for(let lod=0;lod<(id.includes('barricade')?1:3);lod++){
 if(fs.existsSync(path.join(root,'Decoded',id,'LOD'+lod,'model.gltf')))continue;
 const src=fs.readFileSync(path.join(root,'Raw',id+'-lod'+lod+'.glb')),jl=src.readUInt32LE(12),g=JSON.parse(src.subarray(20,20+jl)),bin=src.subarray(28+jl);
 const out=path.join(root,'Decoded',id,'LOD'+lod);fs.mkdirSync(out,{recursive:true});
 for(const image of g.images){
  let view=g.bufferViews[image.bufferView],b=bin.subarray(view.byteOffset||0,(view.byteOffset||0)+view.byteLength);if(!image.name.match(/^[a-zA-Z0-9_-]+$/))throw Error('name');
  const k=new basis.KTX2File(new Uint8Array(b));if(!k.isValid()||!k.startTranscoding())throw Error('Invalid KTX');
  const width=k.getWidth(),height=k.getHeight(),dst=new Uint8Array(k.getImageTranscodedSizeInBytes(0,0,0,13));if(!k.transcodeImage(dst,0,0,0,13,0,-1,-1))throw Error('Could not transcode '+image.name);
  k.close();k.delete();fs.writeFileSync(path.join(out,image.name+'.png'),png(width,height,dst));
  image.uri=image.name+'.png';delete image.mimeType;delete image.bufferView;
 }
 for(const tex of g.textures){tex.source=tex.extensions.KHR_texture_basisu.source;delete tex.extensions.KHR_texture_basisu;if(!Object.keys(tex.extensions).length)delete tex.extensions}
 let offset=0,all=[];
 for(const view of g.bufferViews){const ext=view.extensions?.EXT_meshopt_compression;let b;
  if(ext){b=Buffer.alloc(ext.count*ext.byteStride);MeshoptDecoder.decodeGltfBuffer(b,ext.count,ext.byteStride,bin.subarray(ext.byteOffset||0,(ext.byteOffset||0)+ext.byteLength),ext.mode,ext.filter||'NONE');delete view.extensions.EXT_meshopt_compression;if(!Object.keys(view.extensions).length)delete view.extensions}
  else {const s=view.byteOffset||0;b=bin.subarray(s,s+view.byteLength)}
  view.buffer=0;view.byteOffset=offset;view.byteLength=b.length;all.push(b);offset+=b.length;
  const pad=(-offset)&3;if(pad){all.push(Buffer.alloc(pad));offset+=pad}
 }
 for(const key of ['extensionsRequired','extensionsUsed'])if(g[key])g[key]=g[key].filter(x=>!['KHR_texture_basisu','EXT_meshopt_compression'].includes(x));
 g.buffers=[{uri:'model.bin',byteLength:offset}];fs.writeFileSync(path.join(out,'model.bin'),Buffer.concat(all));fs.writeFileSync(path.join(out,'model.gltf'),JSON.stringify(g));console.log('decoded',id,lod)
}
})().catch(e=>{console.error(e);process.exit(1)});
