"""Material properties shared by the Blender library and the HDRP importer.
Tints are expressed in display RGB. Mask channels: metal / occlusion / detail / smoothness.
"""
from pathlib import Path
import json
src=Path(__file__).resolve().parent
root=src.parents[1]
textures=root/'Assets/Textures/Items_Rust'
palette={}
def add(tile,scale,normal,entries):
    for line in entries.splitlines():
        if not line.strip():continue
        row=line.split()
        name,color=row[:2]
        metal,lo,hi,alpha,ior,glow=map(float,(row[2:]+['1','1.5','0'])[:6])
        palette[name]=dict(name='MAT_'+name,tile=tile,tint=color,metal=metal,smin=lo,smax=hi,alpha=alpha,ior=ior,glow=glow,scale=scale,normal=normal)
add('Steel',.36,.62,"""
Steel c6c6c1 1 .18 .82
Blued 5c666d 1 .24 .83
Gun 414747 1 .19 .72
Iron 878781 1 .1 .69
Nickel e8e5db 1 .42 .94
Zinc bfbfb6 1 .19 .66
Brass f5c477 1 .31 .9
Copper ec9758 1 .23 .85
""")
add('Turned',.103,.54,"""
Machined dddbd3 1 .36 .86
Edge f9f7e9 1 .47 .87
Chrome f6f6f5 1 .58 .98
Gold fdc973 1 .43 .92
Jacket f4ab70 1 .31 .91
DarkSteel 383e41 1 .18 .71
""")
add('Oxide',.46,.86,"""
Rust fff2dc 1 .05 .61
Pitted af8975 1 .08 .62
""")
add('Scarlet',.48,.78,"""
FuelRed fffaf4 1 .05 .85
MedRed ffdac9 1 .15 .93
""")
add('Olive',.57,.79,"""
Olive fffefa 1 .12 .78
Moss 95a59b 1 .08 .7
""")
add('BlackPaint',.34,.66,"""
BlackPaint efeff0 1 .1 .82
Navy 94b7cc 1 .18 .84
""")
add('BoneWhite',.41,.63,"""
Ivory ffffff 1 .09 .84
Amber ffbb50 1 .08 .76
Cobalt 5197b3 1 .11 .84
""")
add('Timber',.53,.81,"""
Split ffe6cc 0 .04 .55
Wood d0ad85 0 .08 .65
Charred 423b36 0 .04 .35
""")
add('Ash',.385,.78,"""
Ash fdeac6 0 .05 .59
Walnut a87955 0 .19 .7
Varnish c77e4c 0 .28 .78
""")
add('Bark',.48,1,"""
Bark f0e0ca 0 .05 .46
Twig c5b29c 0 .06 .45
""")
add('Canvas',.27,1.05,"""
Canvas 74745c 0 .04 .43
Khaki bba072 0 .09 .49
BlackWeb 312f2d 0 .05 .44
Stitch dfcba6 0 .07 .52
Strap 585941 0 .05 .52
NavyCloth 556371 0 .09 .47
""")
add('Gauze',.141,.94,"""
Gauze efe6d0 0 .03 .42
Cotton fdf7e5 0 .06 .44
String ba9362 0 .04 .51
RedCloth b33a2a 0 .04 .48
""")
add('Hide',.28,.9,"""
Leather c08d70 0 .1 .71
Tanned f4c79f 0 .11 .67
Boot 43322b 0 .14 .64
Pelt 88705b 0 .06 .33
""")
add('Granite',.365,1.1,"""
Granite e2ded8 0 .08 .57
Flint 70808b 0 .12 .73
Chalk fff6d9 0 .11 .44
""")
add('Coal',.22,.95,"""
Coal 565455 0 .04 .43
Ore b7b1a9 .88 .18 .78
Mineral 6fb1cb .48 .31 .83
""")
add('Polymer',.147,.72,"""
Rubber 222627 0 .04 .52
Gasket 141513 0 .08 .68
Tape 242728 0 .15 .85
Graphite 414544 0 .13 .74
Plastic 393b39 0 .12 .68
White f3f2e8 0 .14 .82
Cream e8e0c3 0 .16 .81
Blue 467c9b 0 .17 .83
Orange e78836 0 .09 .79
Green 197c5b 0 .16 .84
Red b93627 0 .14 .78
Crimson 892726 0 .09 .87
Yellow edc854 0 .11 .76
Turquoise 6bbfa9 0 .24 .9
Sage 8e9167 0 .12 .71
Dirt 696048 0 .13 .64
Pcb 226555 0 .24 .85
Violet 705689 0 .21 .8
""")
add('Glass',.165,.34,"""
Glass d0e8e9 0 .72 .99 .19 1.52
PET c4e2eb 0 .67 .98 .23 1.47
BrownGlass cd762c 0 .54 .92 .44 1.49
Tint 628885 0 .62 .95 .42 1.5
Optics 426e79 0 .69 1 .68 1.52
Water 6cb5cd 0 .73 1 .43 1.333
Serum 67be66 0 .62 .97 .78 1.34
Solution 3eb5a5 0 .65 .99 .72 1.34
Fuel 781f11 0 .58 .95 .87 1.39
Crystal a3c4bb 0 .68 .94 .64 1.56
Lens bf3e2e 0 .59 .94 .64 1.45
LensB 2c8bc3 0 .59 .94 .66 1.45
Porcelain e4e0d1 0 .54 .96
Diode c2f4a8 0 .55 .97 1 1.5 2.3
Warm ffd99b 0 .43 .91 1 1.5 1.7
Ruby b62a19 0 .51 .93 1 1.5 .75
""")
add('Paper',.24,.82,"""
Paper f5e7cc 0 .04 .46
Kraft af8963 0 .07 .52
Aged d5bc85 0 .05 .46
Marine 286487 0 .07 .65
Foil d2cbac 1 .18 .78
CardRed b14b3c 0 .08 .64
CardBlue 51889b 0 .12 .63
CardGreen 3e8462 0 .09 .62
""")
add('Muscle',.166,1.02,"""
Raw fff9f3 0 .29 .85
Rind aa5745 0 .09 .69
Fat ffe1b4 0 .2 .67
""")
add('Grill',.128,.95,"""
Grill ffdba4 0 .13 .68
Crust 9c7754 0 .11 .57
Bread ffd499 0 .05 .44
""")
add('Marble',.123,.68,"""
Bone f8ddab 0 .1 .64
Jade 427353 0 .39 .97
Leaf 749345 0 .17 .74
Berry 374665 0 .19 .84
Jam ae2034 0 .21 .85
Fungus d0a680 0 .14 .6
""")
add('Labels',1.,.56,"""
Labels ffffff 0 .05 .84
""")
add('Identity',1.,.42,"""
Identity ffffff 0 .15 .86
""")
add('Marks',1.,.54,"""
Marks ffffff 0 .04 .73
""")
if __name__=='__main__':
    (src/'materials.json').write_text(json.dumps({'materials':list(palette.values())},indent=2)+'\n')
    print(len(palette),'materials',len({p['tile'] for p in palette.values()}),'sets')
