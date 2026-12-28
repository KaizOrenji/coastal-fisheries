using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using Meitou.Data.World;
namespace CoastalFisheries;
public sealed class Entry : IMod {
 public const string Rod="900001-CoastalFisheries.mod", Net="900002-CoastalFisheries.mod", Pot="900003-CoastalFisheries.mod";
 public void Initialize(ModContext c){
  c.AddSystem("coastal_fishery",b=>new FisherySystem(b.Data),SystemAnchor.End);
  c.AddItemUse(Rod,u=>Use(u,Gear.Rod));
  c.AddItemUse(Net,u=>Use(u,Gear.Net));
  c.AddItemUse(Pot,u=>Use(u,Gear.Pot));
 }
 static bool Use(ItemUse u,Gear gear){u.World.SystemOf<FisherySystem>()?.Use(u,gear);return true;}
}
public sealed class FisherySystem(PopulationData data) : ITickSystem, IModSaveData {
 const string Thin="50517-Newwworld.mod", Grand="50514-Newwworld.mod", Bait="50567-rebirth.mod";
 const int MaxSessions=64;
 FisheryLedger ledger=new();
 byte[]? unreadableState;
 readonly Dictionary<ulong,Session> sessions=new();
 readonly record struct Session(Gear Gear,Cell Cell,Vector3 Position,double Due,double Expiry,int Marker,Vector3 Prop);
 const string NetMarker="900031-CoastalFisheries.mod", PotMarker="900032-CoastalFisheries.mod";
 static string MarkerId(Gear g)=>g==Gear.Net?NetMarker:PotMarker;
 static string Id(Gear g)=>g==Gear.Rod?Entry.Rod:g==Gear.Net?Entry.Net:Entry.Pot;
 static bool Has(Inventory i,string id)=>i.All().Any(x=>x.Record==id&&x.Quantity>0);
 static bool Worker(World w,CharacterId id,out CharacterCold cold,out Vector3 p){
  cold=null!;p=default;
  if(!w.Characters.TryResolveNext(id,out int slot)||w.Characters.Cold(slot) is not {} c)return false;
  var h=w.Characters.Next[slot];cold=c;p=h.Position;
  return h.Alive&&!h.Dormant&&c.IsPlayer&&c.Animal is null&&!c.InCombat&&c.Inventory!=null&&c.CarriedBy.IsNone&&c.Medical is {Standing:true,Incapacitated:false,BothArmsWork:true}&&h.Velocity.LengthSquared()<4;
 }
 static bool Shore(World w,Vector3 p,Gear g,out Cell cell,out bool deep){
  cell=default;deep=false;
  var nav=w.Walkability;float land=nav.TerrainHeight(p.X,p.Z);
  if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)||!float.IsFinite(land)||land<WorldWater.Height+0.5f||Math.Abs(p.Y-land)>8||nav.AwaitsMesh(p.X,p.Z)||nav.InteriorNear(p,5)!=null||w.Weather?.At(p.X,p.Z) is not {AcidicGround: <=0})return false;
  int wet=0,deepWet=0;float best=10000,bx=0,bz=0;
  foreach(float r in new float[]{8,16,28,44,60}){
   if(g==Gear.Pot&&r>28)break;
   for(int a=0;a<8;a++){
    float angle=a*MathF.PI/4,x=p.X+r*MathF.Cos(angle),z=p.Z+r*MathF.Sin(angle);
    if(nav.AwaitsMesh(x,z))continue;
    float depth=WorldWater.Height-nav.TerrainHeight(x,z);
    if(depth<1.5f||depth>120||!float.IsFinite(depth))continue;
    if(w.Weather?.At(x,z) is not {AcidicWater: <=0})continue;
    if(g==Gear.Pot&&depth>30)continue;
    if(g==Gear.Net&&(depth<4||depth>85))continue;
    wet++;if(depth>=22)deepWet++;
    if(r<best){best=r;bx=x;bz=z;}
   }
  }
  if(wet<(g==Gear.Net?4:2))return false;
  deep=deepWet>=3;cell=Cell.At(bx,bz);return true;
 }
 // Try predictable nearby dry positions; never fall back to an untested point or use a floating worker Y.
 static bool PropPosition(World w,Vector3 p,out Vector3 prop){
  var nav=w.Walkability;prop=default;
  foreach((float dx,float dz) in new (float,float)[]{(4,0),(-4,0),(0,4),(0,-4),(3,3),(-3,3),(3,-3),(-3,-3)}){
   float x=p.X+dx,z=p.Z+dz,y=nav.TerrainHeight(x,z);
   if(!float.IsFinite(y)||y<WorldWater.Height+.5f||Math.Abs(y-p.Y)>5||nav.AwaitsMesh(x,z)||!nav.IsWalkable(x,z,y))continue;
   var pos=new Vector3(x,y,z);
   if(nav.InteriorNear(pos,3)!=null||w.Weather?.At(x,z) is not {AcidicGround: <=0})continue;
   prop=pos;return true;
  }
  return false;
 }
 // The ground object uses a dedicated no-value record, not another harvestable kit.
 // Verify record + position before removing; a stale id must never delete an unrelated item.
 static bool SameMarker(GroundItem m,Session s)=>s.Gear!=Gear.Rod&&m.Item.Record==MarkerId(s.Gear)&&Vector3.DistanceSquared(m.Position,s.Prop)<4;
 static GroundItem? FindMarker(World w,Session s){
  if(s.Gear==Gear.Rod)return null;
  // Exact runtime identity is authoritative. Position rebinding is allowed only after a save reload.
  if(s.Marker>=0)return w.GroundItems.Find(s.Marker) is {} m&&SameMarker(m,s)?m:null;
  var candidates=w.GroundItems.All.Where(m=>SameMarker(m,s)).Take(2).ToArray();
  return candidates.Length==1?candidates[0]:null;
 }
 static void RemoveMarker(World w,Session s){if(FindMarker(w,s) is {} m)w.GroundItems.Take(m.Id);}
 void Close(World w,ulong key,Session s){RemoveMarker(w,s);sessions.Remove(key);}
 void SweepOrphans(World w){
  foreach(var m in w.GroundItems.All.Where(m=>m.Item.Record==NetMarker||m.Item.Record==PotMarker).ToArray())
   if(!sessions.Values.Any(s=>(s.Marker<0||m.Id==s.Marker)&&SameMarker(m,s)))w.GroundItems.Take(m.Id);
 }
 public void Use(ItemUse u,Gear gear){
  World w=u.World;
  if(unreadableState!=null){w.Post("Fishing: saved fishery state is unreadable. Activities paused.");return;}
  if(!Worker(w,u.User,out var c,out var p)){w.Post("Fishing: stand safely on the bank, with both arms free.");return;}
  if(!Shore(w,p,gear,out Cell cell,out bool deep)){w.Post("Fishing: no suitable safe natural water in reach.");return;}
  var id=w.LastingIds.GetOrGive(u.User);if(id.IsNone)return;
  ulong key=id.Value;
  if(sessions.TryGetValue(key,out var old)){
   if(old.Gear!=Gear.Pot){Close(w,key,old);w.Post("Fishing: activity cancelled.");return;}
   if(gear!=Gear.Pot){w.Post("Fishing: retrieve your fish pot first.");return;}
   if(w.GameHours>old.Expiry){Close(w,key,old);w.Post("Fishing: fish pot had expired; set it again.");return;}
   if(Vector3.DistanceSquared(p,old.Position)>16*16||cell!=old.Cell){w.Post("Fishing: return to your original pot.");return;}
   if(FindMarker(w,old) is not {} found){sessions.Remove(key);w.Post("Fishing: the placed pot is no longer here.");return;}
   // A loaded pot may bind once to its unique native marker; later replacement never inherits it.
   if(old.Marker<0)sessions[key]=old=old with {Marker=found.Id};
   if(w.GameHours<old.Due){w.Post("Fishing: the fish pot needs more time.");return;}
   if(Grant(w,c,old,deep)==0){w.Post("Fishing: no available fish or inventory room.");return;}
   Close(w,key,old);return;
  }
  if(sessions.Count>=MaxSessions){w.Post("Fishing: too many activities active.");return;}
  if(gear==Gear.Pot&&sessions.Values.Any(s=>s.Gear==Gear.Pot&&s.Cell==cell)){w.Post("Fishing: a fish pot already occupies this bank.");return;}
  if(gear==Gear.Rod&&!Has(c.Inventory!,Bait)){w.Post("Fishing: a rod needs foul meat bait.");return;}
  if(ledger.Available(cell,w.GameHours,gear)==0){w.Post("Fishing: this water or daily quota is exhausted.");return;}
  int marker=-1; Vector3 prop=p;
  if(gear!=Gear.Rod){
   if(!PropPosition(w,p,out prop)){w.Post("Fishing: no stable dry space to place the equipment.");return;}
   if(sessions.Values.Any(s=>s.Gear!=Gear.Rod&&Vector3.DistanceSquared(s.Prop,prop)<16)){w.Post("Fishing: place gear farther from another worker.");return;}
   var show=data.Items.Create(MarkerId(gear),1,0);if(show==null){w.Post("Fishing: placed equipment data unavailable.");return;}
   marker=w.GroundItems.Place(show,prop,0,null,c.Faction);
  }
  sessions[key]=new(gear,cell,p,w.GameHours+FisheryLedger.Duration(gear),w.GameHours+(gear==Gear.Pot?24:FisheryLedger.Duration(gear)+1),marker,prop);
  w.Post(gear==Gear.Pot?"Fishing: pot set. Return with the pot kit after six game hours.":"Fishing: remain stationary near this bank until the catch.");
 }
 int Grant(World w,CharacterCold c,Session s,bool deep){
  var inv=c.Inventory!;if(!Has(inv,Id(s.Gear)))return 0;
  int n=ledger.Available(s.Cell,w.GameHours,s.Gear),granted=0;
  for(int i=0;i<n;i++){
   var bait=s.Gear==Gear.Rod?inv.All().FirstOrDefault(x=>x.Record==Bait&&x.Quantity>0):null;
   if(s.Gear==Gear.Rod&&bait==null)break;
   var fish=data.Items.Create(deep&&s.Gear==Gear.Net&&i==1?Grand:Thin,1,0);
   if(fish==null||!inv.HasRoomFor(fish)||!inv.Add(fish))break;
   if(bait!=null)inv.RemoveOne(bait);
   if(!ledger.Take(s.Cell,w.GameHours,s.Gear))throw new InvalidOperationException("Fishing ledger changed on serial phase");
   granted++;
  }
  if(granted>0)w.Post($"Fishing: {granted} fish collected.");
  return granted;
 }
 public void SlowWorld(World w){
  if(unreadableState!=null||w.Tick%30!=0)return;
  if(w.Tick%300==0)SweepOrphans(w);
  foreach(var pair in sessions.OrderBy(a=>a.Key).ToArray()){
   var s=pair.Value;if(w.GameHours>s.Expiry){Close(w,pair.Key,s);continue;}
   if(s.Gear==Gear.Pot){
    // Bind as soon as the saved marker becomes uniquely observable, even before collection.
    if(s.Marker<0&&FindMarker(w,s) is {} found)sessions[pair.Key]=s with {Marker=found.Id};
    continue;
   }
   CharacterId id=w.LastingIds.Find(new LastingId(pair.Key));
   if(!Worker(w,id,out var c,out var p)||Vector3.DistanceSquared(p,s.Position)>16*16||!Has(c.Inventory!,Id(s.Gear))||(s.Gear==Gear.Net&&FindMarker(w,s)==null)){Close(w,pair.Key,s);continue;}
   if(w.GameHours<s.Due)continue;
   if(Shore(w,p,s.Gear,out Cell cell,out bool deep)&&cell==s.Cell)Grant(w,c,s,deep);
   Close(w,pair.Key,s);
  }
 }
 // Pot sampling reaches 28 units; allow a small tolerance around the cell edge, not arbitrary remote cells.
 static bool NearCell(Vector3 p,Cell c){
  double xmin=(double)c.X*400,zmin=(double)c.Z*400;
  double dx=Math.Max(0,Math.Max(xmin-p.X,p.X-(xmin+400)));
  double dz=Math.Max(0,Math.Max(zmin-p.Z,p.Z-(zmin+400)));
  return dx*dx+dz*dz<=30*30;
 }
 public void Write(Stream stream){
  if(unreadableState is {} raw){stream.Write(raw);return;}
  using var w=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
  w.Write(2);ledger.Write(w);
  var pots=sessions.Where(s=>s.Value.Gear==Gear.Pot).OrderBy(s=>s.Key).ToArray();
  w.Write(pots.Length);foreach(var p in pots){var s=p.Value;w.Write(p.Key);w.Write(s.Cell.X);w.Write(s.Cell.Z);w.Write(s.Position.X);w.Write(s.Position.Y);w.Write(s.Position.Z);w.Write(s.Due);w.Write(s.Expiry);w.Write(s.Prop.X);w.Write(s.Prop.Y);w.Write(s.Prop.Z);}
 }
 public void Read(Stream stream){
  using var buffer=new MemoryStream();stream.CopyTo(buffer);unreadableState=buffer.ToArray();
  using var r=new BinaryReader(new MemoryStream(unreadableState));
  if(r.ReadInt32()!=2)throw new InvalidDataException("Coastal Fisheries candidate save version not supported.");var next=FisheryLedger.Read(r);int n=r.ReadInt32();
  if(n<0||n>MaxSessions)throw new InvalidDataException();
  var pots=new Dictionary<ulong,Session>();var occupied=new HashSet<Cell>();
  for(int i=0;i<n;i++){ulong id=r.ReadUInt64();Cell cell=new(r.ReadInt32(),r.ReadInt32());Vector3 p=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());double due=r.ReadDouble(),expiry=r.ReadDouble();Vector3 prop=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(id==0||!float.IsFinite(prop.X)||!float.IsFinite(prop.Y)||!float.IsFinite(prop.Z)||!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)||!double.IsFinite(due)||!double.IsFinite(expiry)||due<6||Math.Abs((expiry-due)-18)>1e-6||Vector3.DistanceSquared(p,prop)>16*16||!NearCell(p,cell)||!occupied.Add(cell)||pots.Values.Any(s=>Vector3.DistanceSquared(s.Prop,prop)<16)||!pots.TryAdd(id,new(Gear.Pot,cell,p,due,expiry,-1,prop)))throw new InvalidDataException();}
  if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected trailing coastal fisheries save data.");
  ledger=next;sessions.Clear();foreach(var p in pots)sessions.Add(p.Key,p.Value);unreadableState=null;
 }
}


