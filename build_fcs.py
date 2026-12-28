"""Generate original FCS data, no existing records are cloned or included."""
import pathlib, sys, json, hashlib, os
BASE=pathlib.Path(os.environ['KENSHI_DATA'])
ROOT=pathlib.Path(__file__).parent
OUT=ROOT/'Candidate'/'CoastalFisheries'
sys.path.insert(0,os.environ['KENSHI_MODKIT'])
import kenshimod as k
def b(s):return s.encode() if isinstance(s,str) else s
def id(n):return f'{900000+n}-CoastalFisheries.mod'
def links(items):return [(b(a),x,y,z) for a,x,y,z in items]
def rec(n,t,name,bo={},fl={},lo={},st={},fi={},ex={},ins=[]):
 return dict(instance_count=n,typecode=t,id=0,name=b(name),strid=b(id(n)),mod_data_type=32,
 bool=[(b(a),v)for a,v in bo.items()],float=[(b(a),v)for a,v in fl.items()],long=[(b(a),v)for a,v in lo.items()],vec3=[],vec4=[],
 string=[(b(a),b(v))for a,v in st.items()],filename=[(b(a),b(v))for a,v in fi.items()],
 extra=[(b(a),links(v))for a,v in ex.items()],instances=ins)
F='584-gamedata.base'; I='42159-gamedata.base'; L='2292-gamedata.base'; W='1914-gamedata.base'; C='42304-changes_otto.mod'; G='50514-Newwworld.mod'; T='50517-Newwworld.mod'; B='16855-nodes_otto1.mod'
def item(n,name,desc,value,weight,foot,mesh,mat,ingredients,food=0,production=3,icon=None):
 return rec(n,4,name,{'auto icon image':int(icon is None),'has collision':1,'trade item':1},
 {'charges':food or 1.0,'quality':1.0,'weight kg':weight,'profitability':0.1,'icon zoom':1.1,'icon offset pitch':90.0,'icon offset yaw':90.0},
 {'inventory footprint width':foot[0],'inventory footprint height':foot[1],'inventory sound':4 if food else 2,'item function':3 if food else 0,'slot':7,'stackable':1,'production time':production,'value':value},
 {'description':desc},{'mesh':mesh,'physics file':r'.\data\items\meshes\Item_Generic.xml','icon':icon or ''},
 {'ingredients':[(a,c*100,0,0)for a,c in ingredients],'material':[(mat,0,0,0)]})
def cf_asset(name):return r'.\mods\CoastalFisheries\assets\ '.strip()+name
def own_gear(n,name,desc,value,weight,foot,model,cost,production):
 r=item(n,name,desc,value,weight,foot,cf_asset(model+'.mesh'),id(30),cost,production=production,icon=cf_asset(model+'.png'))
 # Original imported meshes are non-colliding inventory props; the placed copies are visual only.
 r['bool']=[(a,0 if a==b'has collision' else v)for a,v in r['bool']]
 r['filename']=[(a,b'' if a==b'physics file' else v)for a,v in r['filename']]
 return r
rod=own_gear(1,'Reed Line Kit','Hand line and rod for safe shallows. Right-click while stationary on a natural bank; needs foul meat bait. About 1.5 hours.',120,1.3,(2,4),'cf_rod',[(F,1),(I,1)],4)
net=own_gear(2,'Bank Scoop Net Kit','Right-click on a safe bank and wait about 2.5 hours. Up to two fish, subject to stock.',240,3.8,(3,4),'cf_net',[(F,4),(L,1)],6)
pot=own_gear(3,'Woven Fish Pot Kit','Right-click on a safe shallow bank to set it; return to collect after six hours. One pot per bank.',180,2.4,(2,3),'cf_pot',[(F,2),(L,1),(I,1)],6)
def marker(n,model,name):
 r=own_gear(n,name,'Temporary placed fishing equipment; no recipe, trade value or fishing action.',0,0,(1,1),model,[],1)
 r['bool']=[(a,0 if a==b'trade item' else v)for a,v in r['bool']]
 return r
fishmesh=r'.\data\items\meshes\DriedFish01.mesh'
dry=item(4,'Saltless Dried Strips','Air-dried cuts. A conservative ration that consumes two fish, with no free nutrition.',300,1,(1,3),fishmesh,'50516-Newwworld.mod',[(T,2)],food=40,production=3,icon=r'.\data\items\icons\Dried Fish.png')
stew=item(5,'Brackish Root Broth','A hot broth of thinfish and cactus. More nutrition than one fish, but costs water and cactus.',350,1.3,(2,2),r'.\data\items\misc\Cooked Vegetables.mesh','46042-foodstuff.mod',[(T,1),(C,2),(W,1)],food=28,production=2,icon=r'.\data\items\icons\Cooked Vegetables.png')
meal=item(6,'Shorekeeper Meal','A cooked large fish and cactus ration for long journeys.',460,1.6,(2,2),r'.\data\items\misc\Cooked Vegetables.mesh','46042-foodstuff.mod',[(G,1),(C,2),(W,1)],food=38,production=3,icon=r'.\data\items\icons\Cooked Vegetables.png')
rice=item(7,'Marsh Rice Fish Bowl','A wetland ration combining one fish with four riceweed and water.',420,1.6,(2,2),r'.\data\items\misc\Cooked Vegetables.mesh','46042-foodstuff.mod',[(T,1),('42307-changes_otto.mod',4),(W,1)],food=44,production=3,icon=r'.\data\items\icons\Rice Bowl.png')
greens=item(8,'Green Shore Bowl','A terrace-farm meal of thinfish and three greenfruit. Cook with water.',440,1.6,(2,2),r'.\data\items\misc\Cooked Vegetables.mesh','46042-foodstuff.mod',[(T,1),('42309-changes_otto.mod',3),(W,1)],food=42,production=3,icon=r'.\data\items\icons\Cooked Vegetables.png')
travel=item(9,'Coastal Field Ration','Two dried fish portions with wheatstraw, pressed into a compact travel ration.',500,1.4,(2,2),r'.\data\items\meshes\DriedFish01.mesh','50516-Newwworld.mod',[(id(4),2),('1913-gamedata.base',3),(W,1)],food=85,production=4,icon=r'.\data\items\icons\Dried Fish.png')
def station(n,name,desc,part,func,category,iron,usex):
 return rec(n,0,name,{'creates player town':1,'is interior furniture':1,'is exterior furniture':1},
 {'build speed mult':1.0,'building height':17.0,'hardness':30.0,'max slope':20.0,'scale':1.0,'output rate':1.0},
 {'build materials':iron,'max operators':1,'power output':0,'storage size height':12,'storage size width':12,'path mode':2,'exterior material':2,'interior material':3,'node type':1},
 {'building category':category,'Description':desc},
 {},{'parts':[(part,0,100,0)],'construction':[(I,iron,0,0)],'functionality':[(id(func),0,0,0)]},
 [(b'cf_use_1',b'1183-gamedata.base',(usex,0.0,0.0),(1.0,0.0,0.0,0.0),[])])
def func(n,name,items,stat):
 return rec(n,62,name,{'has progress bar when used':1},
 {'hunger rate':1.0,'production mult':1.0,'use range':15.0},{'function':10,'max operators':1,'stat used':stat,'tech level':0},
 {},{}, {'animation':[('43871-rebirth.mod',0,0,0)],'item crafts':[(id(i),5,0,0)for i in items]})
def research(n,name,desc,lev,books,time,buildings,items,requires=[]):
 return rec(n,21,name,{}, {'production mult':1.0,'repeat mult':1.0},
 {'level':lev,'money':0,'repeats':0,'time':time},
 {'category':'Farming','description':desc},{},
 {'cost':[(B,books,0,0)],'enable buildings':[(id(i),0,0,0)for i in buildings],
 'enable item':[(id(i),0,0,0)for i in items],'requirements':[(id(i),0,0,0)for i in requires]})
records=[rod,net,pot,dry,stew,meal,rice,greens,travel,
 station(10,'Coastal Kit Bench','Build and repair fishing equipment from cloth, leather and metal.', '2259-gamedata.base',11,'CRAFTING',3,12.0),
 func(11,'Coastal kit preparation',[1,2,3],13),
 station(12,'Shore Kitchen','Preserve and cook sustainable fish catches.', '5365-furniture_otto.mod',13,'FOOD',2,12.5),
 func(13,'Shore cooking',[4,5,6,7,8,9],13),
 research(20,'Bank fishing','Learn to make a fishing line kit and prepare dried fish and root broth.',1,1,4,[10,12],[1,4,5]),
 research(21,'Shore equipment','Unlock nets and woven fish pots; shared fish stocks remain finite.',2,2,6,[],[2,3],[20]),
 research(22,'Regional coastal rations','Learn marsh rice, greenfruit and large-fish coastal meals.',2,1,4,[],[6,7,8],[20]),
 research(23,'Travel preservation','Prepare compact preserved travel rations.',3,2,6,[],[9],[22]),
 rec(30,44,'CF_Palette',{}, {'specular mult':0.30,'tile X':1.0,'tile Y':1.0},{'material type':2},{},{'texture map':cf_asset('cf_palette_dif.dds'),'normal map':cf_asset('cf_palette_nml.dds')}),
 marker(31,'cf_net','Placed scoop net (temporary)'),marker(32,'cf_pot','Placed fish pot (temporary)')]
mod={'filetype':16,'mod_version':1,'author':b'KaizOrenji','description':b'Original sustainable coastal fisheries, Meitou 0.53 candidate','dependencies':b'','references':b'gamedata.base','unknown':0,'records':records,'tail':b''}
OUT.mkdir(parents=True,exist_ok=True)
path=OUT/'CoastalFisheries.mod'
k.gravar(path,mod)
out=k.ler(path)
assert k.serializar(out)==path.read_bytes()
assert len(out['records'])==len(records)
assert len({r['strid']for r in records})==len(records)
native=set()
for f in BASE.glob('*'):
 if f.suffix not in ('.base','.mod'):continue
 try: native.update(r['strid']for r in k.ler(f)['records'])
 except Exception:continue
own={r['strid']for r in records}
assert not (native&own)
for r in records:
 for cat,items in r['extra']:
  for target,*_ in items: assert target in own|native,(r['strid'],cat,target)
 for _,target,*_ in r['instances']:assert target in own|native
 for kind,val in r['filename']:
  if val:
   decoded=val.decode().removeprefix('.\\')
   p=(OUT/pathlib.Path(decoded).relative_to('mods/CoastalFisheries')) if decoded.startswith('mods\\CoastalFisheries\\') else BASE.parent/decoded
   assert p.exists(),(r['strid'],kind,p)
manifest={'id':'kaizorenji.coastalfisheries','apiVersion':11,'version':'0.2.1','gameVersion':'=0.53.0','assemblies':['CoastalFisheries.dll'],'entry':'CoastalFisheries.Entry'}
(OUT/'meitou.json').write_text(json.dumps(manifest,indent=2)+'\n')
print(f'FCS {len(records)} original records; references and files valid; deterministic roundtrip; sha256 {hashlib.sha256(path.read_bytes()).hexdigest()}')

