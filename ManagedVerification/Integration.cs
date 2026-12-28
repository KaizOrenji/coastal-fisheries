using System.Numerics;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Simulation.Items;
using Meitou.Simulation.Saving;
internal static class Integration
{
    const string Mod = "kaizorenji.coastalfisheries";
    static int checks;
    internal static void Run(string installPath,string staged,string output){
        if(Directory.Exists(output)||File.Exists(output))throw new IOException("Use a new fixture directory");
        ModList.UseNoMods(); Meitou.Data.World.LoadCaches.Root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!,"cache");
        var install=GameInstall.Open(installPath); var db=GameDatabase.Load(LoadOrder.BaseGame(install));
        string mod=Path.Combine(Path.GetFullPath(staged),"CoastalFisheries.mod"); var native=FcsReader.ReadFile(mod); Check(native.Records.Count==20,"Native FCS reads all 20 original records"); db.Apply(native,"CoastalFisheries.mod");
        var levels=WorldLevelData.LoadBaseGame(install);var towns=levels.Towns().ToArray();var appearances=new GeneratedAppearances(db,install.Root);var data=PopulationData.Create(db,towns,appearances,level:levels.Level);
        var start=NewGameStart.Find(NewGameStart.LoadAll(db),"Wanderer")!;var walk=new OpenGroundWalkability((_,_)=>150); World? active=null;
        var version=typeof(ModHost).Assembly.GetName().Version!;var host=ModHost.Load(new ModHostOptions([new ModInfo("CoastalFisheries",mod,ModSource.Local)],db,data,()=>active,GameVersion:new CodeModVersion(version.Major,version.Minor,version.Build)));
        Check(host.Mods.Count==1&&host.Notices.Count==0&&version.Minor==53,"Stock managed host accepts the original candidate 0.53");
        using var world=Open(); var state=world.Systems.OfType<IModSaveData>().Single(s=>s.GetType().FullName=="CoastalFisheries.FisherySystem");
        using var inner=new MemoryStream();using(var writer=new BinaryWriter(inner,System.Text.Encoding.UTF8,true)){
            writer.Write(2);writer.Write(2L);writer.Write(7);writer.Write(55d);writer.Write(1);writer.Write(3);writer.Write(4);writer.Write(2d);writer.Write(55d);
            writer.Write(1);writer.Write(123UL);writer.Write(3);writer.Write(4);writer.Write(1250f);writer.Write(150f);writer.Write(1650f);writer.Write(61d);writer.Write(79d);writer.Write(1254f);writer.Write(150f);writer.Write(1650f);
        }
        byte[] payload=inner.ToArray();inner.Position=0;state.Read(inner);var captured=new Dictionary<string,byte[]>();host.CaptureSaveData(world,captured);Check(captured.TryGetValue(Mod,out var envelope)&&Payload(envelope).SequenceEqual(payload),"Native capture preserves spent stock and a persistent pot exactly");
        var save=SaveCapture.Capture(world,data,new SaveClock(2,7,0),options:new SaveCaptureOptions{DataFiles=db.Files,Levels=levels,Placements=towns,Seed=world.Seed});host.CaptureSaveData(world,save.ModData);save.Write(output);
        using var restored=Open(output);var round=new Dictionary<string,byte[]>();host.CaptureSaveData(restored,round);Check(round[Mod].SequenceEqual(captured[Mod]),"Native synthetic save/reload retains stock, quota and pot payload");
        using var trailing=Open(); var trailingState=trailing.Systems.OfType<IModSaveData>().Single(s=>s.GetType().FullName=="CoastalFisheries.FisherySystem");
        byte[] extended=[..payload,0x55];bool refused=false;try{trailingState.Read(new MemoryStream(extended));}catch(InvalidDataException){refused=true;}
        var trailingCapture=new Dictionary<string,byte[]>();host.CaptureSaveData(trailing,trailingCapture);
        Check(refused && Payload(trailingCapture[Mod]).SequenceEqual(extended),"Unexpected trailing payload is rejected and preserved exactly");
        byte[] corrupt=captured[Mod].ToArray();int payloadStart=PayloadStart(corrupt);corrupt[payloadStart]=0xff;
        using var malformed=Open();host.RestoreSaveData(malformed,new Dictionary<string,byte[]>{{Mod,corrupt}});var after=new Dictionary<string,byte[]>();host.CaptureSaveData(malformed,after);
        var prop=data.Items.Create("900032-CoastalFisheries.mod",1,0)??throw new InvalidDataException("Missing original pot prop");
        int marker=malformed.GroundItems.Place(prop,new Vector3(1254,150,1650),0,null,malformed.Player.Faction);
        var invalidSystem=malformed.Systems.OfType<ITickSystem>().Single(s=>s.GetType().FullName=="CoastalFisheries.FisherySystem");
        invalidSystem.SlowWorld(malformed);
        bool keptProp=malformed.GroundItems.Find(marker) is not null;
        Check(keptProp,"Unreadable state cannot delete an existing native fishing prop during the orphan sweep");
        bool preserved=after.TryGetValue(Mod,out var raw)&&raw.SequenceEqual(corrupt);Console.WriteLine($"CORRUPTION: preserved={preserved}; recapturedLength={raw?.Length}; originalLength={corrupt.Length}");
        Check(preserved,"Malformed internal version preserved byte-for-byte by native capture");
        // A separate synthetic bank: terrain above water on the east, submerged west; neutral weather.
        var shore=new OpenGroundWalkability((x,_)=>x<0?80:105);
        var shoreSystems=StandardSystems.Build(data,shore,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;
        using var bank=new World(new WorldSettings{Seed=176},shore,shoreSystems);active=bank;
        shoreSystems.OfType<PopulationSystem>().Single().StartPlayer(bank,start);bank.Weather=new NeutralWeather();bank.TellReady(false);
        var hero=bank.Squads.Find(bank.Player.Squad)!.Leader;bank.Characters.Place(hero.Slot,new Vector3(6,105,0),0);
        var person=bank.Characters.Cold(hero.Slot)!;var inv=person.Inventory!;
        var fishing=bank.Systems.OfType<ITickSystem>().Single(s=>s.GetType().FullName=="CoastalFisheries.FisherySystem");
        var use=fishing.GetType().GetMethod("Use")!;var gearType=use.GetParameters()[1].ParameterType;
        ItemInstance Add(string record){var item=data.Items.Create(record,1,0)??throw new InvalidDataException(record);if(!inv.Add(item))throw new InvalidOperationException("Fixture needs inventory room: "+record);return item;}
        void Use(ItemInstance item,string gear)=>use.Invoke(fishing,[new ItemUse(bank,hero,item,inv),Enum.Parse(gearType,gear)]);
        int Fish()=>inv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity);
        var rod=Add("900001-CoastalFisheries.mod");var bait=Add("50567-rebirth.mod");int before=Fish();
        bank.Weather=new NeutralWeather(1);bank.GameHours=7;Use(rod,"Rod");bank.GameHours=8.6;fishing.SlowWorld(bank);
        Check(Fish()==before && inv.All().Any(x=>ReferenceEquals(x,bait)),"Native fishing refuses acidic water without consuming bait");
        bank.Weather=new NeutralWeather();bank.GameHours=10;Use(rod,"Rod");
        bank.GameHours=11;fishing.SlowWorld(bank);Check(Fish()==before,"Synthetic native rod has no early catch");
        bank.GameHours=11.6;fishing.SlowWorld(bank);Check(Fish()==before+1 && !inv.All().Any(x=>ReferenceEquals(x,bait)),"Native rod catches exactly one fish after due time and consumes its bait");
        var net=Add("900002-CoastalFisheries.mod");before=Fish();Use(net,"Net");Check(bank.GroundItems.All.Count(x=>x.Item.Record=="900031-CoastalFisheries.mod")==1,"Native net places one original prop on synthetic dry bank");
        bank.GameHours=14.2;fishing.SlowWorld(bank);Check(Fish()==before+2 && !bank.GroundItems.All.Any(x=>x.Item.Record=="900031-CoastalFisheries.mod"),"Native net catches two and removes its visual prop on completion");
        var pot=Add("900003-CoastalFisheries.mod");before=Fish();Use(pot,"Pot");Check(bank.GroundItems.All.Count(x=>x.Item.Record=="900032-CoastalFisheries.mod")==1,"Native pot places one original prop");
        bank.GameHours=17;Use(pot,"Pot");Check(Fish()==before && bank.GroundItems.All.Any(x=>x.Item.Record=="900032-CoastalFisheries.mod"),"Pot remains in place when collection is premature");
        string potSave=output+"-pot";var potFile=SaveCapture.Capture(bank,data,new SaveClock(0,17,0),options:new SaveCaptureOptions{DataFiles=db.Files,Levels=levels,Placements=towns,Seed=bank.Seed});host.CaptureSaveData(bank,potFile.ModData);potFile.Write(potSave);
        var restoredBankSystems=StandardSystems.Build(data,shore,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;
        using var bankReload=new World(new WorldSettings{Seed=176},shore,restoredBankSystems);active=bankReload;
        var bankFile=SaveGame.Load(potSave);SaveLoader.Load(bankReload,bankFile,data,new SaveLoadOptions{Appearances=appearances});bankReload.Weather=new NeutralWeather();host.RestoreSaveData(bankReload,bankFile.ModData);bankReload.TellReady(true);
        var reloadHero=bankReload.Squads.Find(bankReload.Player.Squad)!.Leader;var reloadInv=bankReload.Characters.Cold(reloadHero.Slot)!.Inventory!;
        Check(bankReload.GroundItems.All.Count(x=>x.Item.Record=="900032-CoastalFisheries.mod")==1,"Native save/reload retains the placed pot prop in the synthetic world");
        var reloadedFishery=bankReload.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
        var reloadedPot=reloadInv.All().Single(x=>x.Record=="900003-CoastalFisheries.mod");int reloadBefore=reloadInv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity);
        bankReload.GameHours=20.3;use.Invoke(reloadedFishery,[new ItemUse(bankReload,reloadHero,reloadedPot,reloadInv),Enum.Parse(gearType,"Pot")]);
        Check(reloadInv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity)==reloadBefore+1 && !bankReload.GroundItems.All.Any(x=>x.Item.Record=="900032-CoastalFisheries.mod"),"Native persistent pot can be found by position after reload and retrieved once");
        use.Invoke(reloadedFishery,[new ItemUse(bankReload,reloadHero,reloadedPot,reloadInv),Enum.Parse(gearType,"Pot")]);
        Check(reloadInv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity)==reloadBefore+1,"A repeated pot use cannot duplicate the completed catch");
        Console.WriteLine($"PASS {checks} baseline checks");
        World Open(string? load=null){var systems=StandardSystems.Build(data,walk,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;var w=new World(new WorldSettings{Seed=175},walk,systems);active=w;if(load is null)systems.OfType<PopulationSystem>().Single().StartPlayer(w,start);else{var file=SaveGame.Load(load);SaveLoader.Load(w,file,data,new SaveLoadOptions{Appearances=appearances});host.RestoreSaveData(w,file.ModData);}w.TellReady(load is not null);return w;}
    }
    sealed class NeutralWeather(float acid=0) : IWeatherSource{
        public WeatherHere? At(float x,float z)=>new(default,0,0,acid,0,0);
        public IReadOnlyList<WeatherAffectZone> Zones=>[];
        public IReadOnlyList<WeatherRegionSnapshot> Regions=>[];
    }
    static int PayloadStart(byte[] bytes){using var reader=new BinaryReader(new MemoryStream(bytes));if(System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4))!="MTMD"||reader.ReadInt32()!=1||reader.ReadInt32()!=1||reader.ReadString()!="coastal_fishery")throw new InvalidDataException("Unexpected native envelope");int n=reader.ReadInt32();if(n!=bytes.Length-reader.BaseStream.Position)throw new InvalidDataException("Unexpected native length");return (int)reader.BaseStream.Position;}
    static byte[] Payload(byte[] bytes)=>bytes[PayloadStart(bytes)..];
    static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);checks++;Console.WriteLine("OK "+name);}
}
