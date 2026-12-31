import sys
from build123d import *
# Gera a F3.step (build123d 0.15): python3 F3.py F3.step
# desenho: X para a direita, Y para baixo a partir do canto de cima à esquerda; no modelo Y para cima (y = 90 - Y), topo em Z0
def box(x0,x1,Y0,Y1,d,r=0):
    s=Location(((x0+x1)/2,90-(Y0+Y1)/2,0))*(RectangleRounded(x1-x0,Y1-Y0,r) if r else Rectangle(x1-x0,Y1-Y0))
    return extrude(s,amount=-d)
def cyl(X,Y,d,z0,z1): return Location((X,90-Y,(z0+z1)/2))*Cylinder(d/2,z1-z0)
p=Location((70,45,-15))*Box(140,90,30)
e=p.edges().filter_by(Axis.X).filter_by(lambda e: e.center().Z>-.1 and e.center().Y>89.9)
p=chamfer(e,2)
p-=box(-5,20,-5,95,8)
p-=box(-5,145,75,95,14)
p-=box(28,58,8,30,10,5)
p-=box(28,68,38,68,12,5)-cyl(48,53,12,-12,0)
p-=box(115,160,8,28,8,5)
p-=box(68,88,8,28,30,5)
p-=cyl(90,53,24,-30,0)
p-=cyl(120,40,8,-30,0); p-=cyl(120,40,16,-5,0)
p-=cyl(102,18,8,-30,0); p-=cyl(102,18,16,-30,-25)
p-=cyl(108,60,8,-30,0)
for X,a in((120,5),(132,15)):
    # em cima no Y60; desce indo para Y menor (y maior)
    p-=Location((X,30,0),(a,0,0))*Cylinder(4,100)
p-=Location((7.5,56,-20),(0,90,0))*Cylinder(3,15)
p-=Location((15+0.9013,56,-20),(0,90,0))*Cone(3,0,1.8026)  # ponta da broca, 118 graus
print(p.volume,p.bounding_box(),len(p.faces()),len(p.solids()))
s=p.solids()[0]; s.label="F3"
export_step(s,sys.argv[1])
