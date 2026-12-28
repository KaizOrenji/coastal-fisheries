"""CPU procedural textures and high-contrast icons, no external art."""
from PIL import Image,ImageDraw
import pathlib, json, math, random
ROOT=pathlib.Path(__file__).parent
ASSET=ROOT/'Candidate'/'CoastalFisheries'/'assets'
PALETTE=[(92,59,32),(153,105,49),(43,38,30),(174,151,95),(109,123,115),(69,61,44),(73,88,77),(193,162,100)]
rng=random.Random(5193)
im=Image.new('RGB',(256,256));px=im.load()
for y in range(256):
  for x in range(256):
    c=(x//64)+4*(1-y//128)
    d=rng.randrange(-10,11)+int(6*math.sin(x*.45))
    px[x,y]=tuple(max(0,min(255,p+d))for p in PALETTE[c])
im.save(ASSET/'cf_palette_dif.dds',pixel_format='DXT1')
Image.new('RGB',(128,128),(128,128,255)).save(ASSET/'cf_palette_nml.dds',pixel_format='DXT1')
for f in ASSET.glob('*.dds'):
  with Image.open(f)as test:test.load();assert test.width in (128,256)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):
  n=math.sqrt(dot(a,a));return tuple(x/n for x in a) if n>1e-10 else (0,0,1)
view=unit((1.3,-1.7,1.4)); right=unit(cross((0,0,1),view)); up=cross(view,right)
light=unit((-.8,-1.1,2))
geom=json.loads((ROOT/'geometry.json').read_text())
montage=Image.new('RGB',(600,220),(20,21,24));md=ImageDraw.Draw(montage)
for index,(name,o) in enumerate(geom.items()):
  verts=o['vertices'];faces=o['faces']
  coords=[(dot(v,right),dot(v,up),dot(v,view))for v in verts]
  xmin=min(v[0]for v in coords);xmax=max(v[0]for v in coords)
  ymin=min(v[1]for v in coords);ymax=max(v[1]for v in coords)
  scale=320/max(xmax-xmin,ymax-ymin)
  point=[(192+(x-(xmin+xmax)/2)*scale,192-(y-(ymin+ymax)/2)*scale,z)for x,y,z in coords]
  im=Image.new('RGBA',(384,384),(0,0,0,0));draw=ImageDraw.Draw(im)
  for i in sorted(range(len(faces)),key=lambda i:sum(point[j][2]for j in faces[i])/len(faces[i])):
    p=faces[i];a,b,c=(verts[j]for j in p[:3])
    normal=unit(cross(sub(b,a),sub(c,a)))
    shade=.55+.45*abs(dot(normal,light))
    col=tuple(min(255,int(n*shade+18))for n in PALETTE[o['colours'][i]])
    draw.polygon([point[j][:2]for j in p],fill=(*col,255))
  im=im.resize((192,192),Image.Resampling.LANCZOS)
  im.save(ASSET/(name+'.png'))
  montage.paste(im,(index*200+4,4),im);md.text((index*200+9,202),name.replace('cf_','').upper(),fill=(240,240,240))
montage.save(ROOT/'props_preview.png')
print('Original DDS atlas, flat normal and 3 CPU-rendered transparent PNG icons; decoded all DDS and no external source art.')

