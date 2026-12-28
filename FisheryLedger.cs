using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
namespace CoastalFisheries;
public enum Gear { Rod, Net, Pot }
public readonly record struct Cell(int X,int Z) {
 public static Cell At(float x,float z) => new((int)Math.Floor(x/400),(int)Math.Floor(z/400));
}
public sealed class FisheryLedger {
 public const int CellCap=5, DayCap=10, MaxCells=10000;
 readonly Dictionary<Cell,(double Stock,double Time)> cells=new();
 long day=-1; int daily; double latest=-1;
 public static double Duration(Gear g)=>g switch {Gear.Rod=>1.5,Gear.Net=>2.5,_=>6};
 public static int Limit(Gear g)=>g==Gear.Net?2:1;
 public double Stock(Cell cell,double now) {
  if(!cells.TryGetValue(cell,out var s)) return CellCap;
  return Math.Min(CellCap,s.Stock+Math.Max(0,now-s.Time)/5);
 }
 public int Available(Cell cell,double now,Gear g) {
  if(!double.IsFinite(now)||now<0||now/24>long.MaxValue||now<latest) return 0;
  latest=now;
  if(!cells.ContainsKey(cell)&&cells.Count>=MaxCells) return 0;
  long d=(long)Math.Floor(now/24);
  if(d<day) return 0;
  if(d>day){day=d;daily=0;}
  return Math.Min(Limit(g),Math.Min(DayCap-daily,(int)Math.Floor(Stock(cell,now))));
 }
 public bool Take(Cell cell,double now,Gear g) {
  if(Available(cell,now,g)<=0)return false;
  cells[cell]=(Stock(cell,now)-1,now);daily++;return true;
 }
 public void Write(BinaryWriter w) {
  w.Write(day);w.Write(daily);w.Write(latest);w.Write(cells.Count);
  foreach(var p in cells.OrderBy(x=>x.Key.X).ThenBy(x=>x.Key.Z)){w.Write(p.Key.X);w.Write(p.Key.Z);w.Write(p.Value.Stock);w.Write(p.Value.Time);}
 }
 public static FisheryLedger Read(BinaryReader r) {
  var l=new FisheryLedger();l.day=r.ReadInt64();l.daily=r.ReadInt32();l.latest=r.ReadDouble();int n=r.ReadInt32();
  if(l.day < -1||!double.IsFinite(l.latest)||l.latest< -1||l.latest/24>=long.MaxValue||l.daily<0||l.daily>DayCap||n<0||n>MaxCells)throw new InvalidDataException();
  if(l.day==-1 ? l.latest!=-1||l.daily!=0||n!=0 : l.latest<0||l.day>(long)Math.Floor(l.latest/24)||(l.daily>0&&n==0))throw new InvalidDataException("Inconsistent fishery clock or quota.");
  for(int i=0;i<n;i++){Cell c=new(r.ReadInt32(),r.ReadInt32());double s=r.ReadDouble(),t=r.ReadDouble();
   if(!double.IsFinite(s)||!double.IsFinite(t)||s<0||s>CellCap||t<0||t>l.latest||!l.cells.TryAdd(c,(s,t)))throw new InvalidDataException();}
  return l;
 }
}


