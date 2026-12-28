using Meitou.Simulation.Bodies;
using Meitou.Simulation.Player;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;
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
using Meitou.Simulation.Trading;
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
        Check(host.Mods.Count==1&&host.Notices.Count==0&&version.Minor==27,"Stock managed host accepts the original candidate 0.27");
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
        void Click(World w,CharacterId actor,ItemInstance item,Inventory inventory){
            var index=inventory.All().ToList().IndexOf(item);
            if(index<0)throw new InvalidOperationException("Click fixture item missing");
            var token=new InventoryItemToken(index,item.Record,item.Section,item.X,item.Y,item.Quantity,item.Quality);
            w.SystemOf<PlayerSystem>()!.Inputs(w,[new QuickMoveItem(actor,token,false,false){Tick=w.Tick}]);
        }
        void Use(ItemInstance item,string gear)=>Click(bank,hero,item,inv);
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
        bankReload.GameHours=20.3;Click(bankReload,reloadHero,reloadedPot,reloadInv);
        Check(reloadInv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity)==reloadBefore+1 && !bankReload.GroundItems.All.Any(x=>x.Item.Record=="900032-CoastalFisheries.mod"),"Native persistent pot can be found by position after reload and retrieved once");
        Click(bankReload,reloadHero,reloadedPot,reloadInv);
        Check(reloadInv.All().Where(x=>x.Record is "50517-Newwworld.mod" or "50514-Newwworld.mod").Sum(x=>x.Quantity)==reloadBefore+1,"A repeated pot use cannot duplicate the completed catch");
        const string Thin="50517-Newwworld.mod", Grand="50514-Newwworld.mod", Rod="900001-CoastalFisheries.mod", Net="900002-CoastalFisheries.mod", Pot="900003-CoastalFisheries.mod", Bait="50567-rebirth.mod", NetProp="900031-CoastalFisheries.mod";
        int extraChecks=0,extraFailures=0;
        void Observe(bool ok,string name){extraChecks++;if(!ok)extraFailures++;Console.WriteLine("EXTRA "+(ok?"PASS ":"FAIL ")+name);}
        World TestWorld(IWalkability terrain,IWeatherSource weather){
            var ss=StandardSystems.Build(data,terrain,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;
            var w=new World(new WorldSettings{Seed=177},terrain,ss);active=w;
            ss.OfType<PopulationSystem>().Single().StartPlayer(w,start);w.Weather=weather;w.TellReady(false);return w;
        }
        IWalkability narrow=new OpenGroundWalkability((x,z)=>x<0||x>=10||z>=1?80:105);
        using(var nw=TestWorld(narrow,new NeutralWeather())){
          var h=nw.Squads.Find(nw.Player.Squad)!.Leader;nw.Characters.Place(h.Slot,new Vector3(6,105,0),0);
          var ni=nw.Characters.Cold(h.Slot)!.Inventory!;var gear=data.Items.Create(Net,1,0)!;
          if(!ni.Add(gear))throw new InvalidOperationException("Narrow bank cannot add kit");
          var sys=nw.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          int F()=>ni.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity);
          nw.GameHours=3;use.Invoke(sys,[new ItemUse(nw,h,gear,ni),Enum.Parse(gearType,"Net")]);
          var placed=nw.GroundItems.All.SingleOrDefault(x=>x.Item.Record==NetProp);
          bool valid=placed!=null&&narrow.TerrainHeight(placed.Position.X,placed.Position.Z)>=100.5f&&Math.Abs(placed.Position.Y-narrow.TerrainHeight(placed.Position.X,placed.Position.Z))<.001f;
          Console.WriteLine($"NARROW prop={placed?.Position}, terrain={(placed==null?float.NaN:narrow.TerrainHeight(placed.Position.X,placed.Position.Z))}");
          Observe(valid,"Net visual prop rests on a genuinely dry safe bank");
          if(placed!=null){
            nw.GroundItems.Take(placed.Id);var decoy=data.Items.Create(NetProp,1,0)!;
            int duplicate=nw.GroundItems.Place(decoy,placed.Position,0,null,nw.Player.Faction);
            int f0=F();nw.GameHours=5.6;sys.SlowWorld(nw);
            Observe(F()==f0,"Known live marker cannot be replaced by a duplicate record at its old coordinates");
            Console.WriteLine($"DECOY before={f0}, after={F()}, remains={nw.GroundItems.Find(duplicate)!=null}");
          }
        }
        foreach(bool twoPots in new[]{true,false}){
          using var dw=Open();var ds=dw.Systems.OfType<IModSaveData>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          using var ms=new MemoryStream();using(var bw=new BinaryWriter(ms,System.Text.Encoding.UTF8,true)){
            bw.Write(2);bw.Write(2L);bw.Write(twoPots?0:1);bw.Write(55d);bw.Write(twoPots?0:1);
            if(!twoPots){bw.Write(3);bw.Write(4);bw.Write(4d);bw.Write(56d);}
            bw.Write(twoPots?2:0);
            if(twoPots)foreach(ulong id in new ulong[]{123,124}){bw.Write(id);bw.Write(3);bw.Write(4);bw.Write(1250f+(id-123)*6);bw.Write(150f);bw.Write(1650f);bw.Write(61d);bw.Write(79d);bw.Write(1254f+(id-123)*6);bw.Write(150f);bw.Write(1650f);}
          }
          byte[] bytes=ms.ToArray();bool bad=false;try{ds.Read(new MemoryStream(bytes));}catch(InvalidDataException){bad=true;}
          var cap=new Dictionary<string,byte[]>();host.CaptureSaveData(dw,cap);
          Observe(bad&&Payload(cap[Mod]).SequenceEqual(bytes),twoPots?"Same-cell duplicate pots in a save rejected and original bytes preserved":"Impossible cell timestamp newer than ledger watermark rejected and bytes preserved");
        }
        using(var aw=TestWorld(shore,new AcidGroundWeather())){
          var h=aw.Squads.Find(aw.Player.Squad)!.Leader;aw.Characters.Place(h.Slot,new Vector3(6,105,0),0);var ai=aw.Characters.Cold(h.Slot)!.Inventory!;
          var rr=data.Items.Create(Rod,1,0)!;var bb=data.Items.Create(Bait,1,0)!;if(!ai.Add(rr)||!ai.Add(bb))throw new InvalidOperationException("Acid bank needs inventory space");
          var sys=aw.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          int F()=>ai.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity);
          int f0=F();aw.GameHours=3;use.Invoke(sys,[new ItemUse(aw,h,rr,ai),Enum.Parse(gearType,"Rod")]);aw.GameHours=4.6;sys.SlowWorld(aw);
          Observe(F()==f0&&ai.All().Any(x=>ReferenceEquals(x,bb)),"Acidic dry ground rejected even when adjacent water is neutral");
        }
        using(var full=TestWorld(shore,new NeutralWeather())){
          var h=full.Squads.Find(full.Player.Squad)!.Leader;full.Characters.Place(h.Slot,new Vector3(6,105,0),0);
          var thin=data.Items.Create(Thin,1,0)!;
          Inventory? fi=null;ItemInstance? rr=null,bb=null;
          for(int height=2;height<=12&&fi is null;height++) for(int width=2;width<=12&&fi is null;width++){
            var test=new Inventory(width,height);var r=data.Items.Create(Rod,1,0)!;var b=data.Items.Create(Bait,1,0)!;
            if(test.Add(r)&&test.Add(b)&&!test.HasRoomFor(thin)){fi=test;rr=r;bb=b;}
          }
          if(fi is not null&&rr is not null&&bb is not null){
            full.Characters.Cold(h.Slot)!.Inventory=fi;
            var sys=full.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
            int F()=>fi.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity);
            int f0=F();full.GameHours=3;use.Invoke(sys,[new ItemUse(full,h,rr,fi),Enum.Parse(gearType,"Rod")]);full.GameHours=4.6;sys.SlowWorld(full);
            var cap=new Dictionary<string,byte[]>();host.CaptureSaveData(full,cap);using var br=new BinaryReader(new MemoryStream(Payload(cap[Mod])));
            br.ReadInt32();br.ReadInt64();int spent=br.ReadInt32();br.ReadDouble();int cells=br.ReadInt32();
            Observe(F()==f0&&fi.All().Any(x=>ReferenceEquals(x,bb))&&spent==0&&cells==0,"Full inventory does not grant fish, consume bait or spend stock/quota");
          }else throw new InvalidOperationException("No native inventory dimensions can isolate a full rod/bait fixture");
        }
        // A genuine reload must refuse an ambiguous extra prop at the saved placement position.
        var dupReloadSystems=StandardSystems.Build(data,shore,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;
        using(var drw=new World(new WorldSettings{Seed=176},shore,dupReloadSystems)){
          active=drw;var file=SaveGame.Load(potSave);SaveLoader.Load(drw,file,data,new SaveLoadOptions{Appearances=appearances});
          drw.Weather=new NeutralWeather();host.RestoreSaveData(drw,file.ModData);drw.TellReady(true);
          var dh=drw.Squads.Find(drw.Player.Squad)!.Leader;var di=drw.Characters.Cold(dh.Slot)!.Inventory!;
          var dp=di.All().Single(x=>x.Record==Pot);
          var original=drw.GroundItems.All.Single(x=>x.Item.Record=="900032-CoastalFisheries.mod");
          drw.GroundItems.Place(data.Items.Create("900032-CoastalFisheries.mod",1,0)!,original.Position,0,null,drw.Player.Faction);
          var sys=drw.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          int F()=>di.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity);
          int f0=F();drw.GameHours=20.3;use.Invoke(sys,[new ItemUse(drw,dh,dp,di),Enum.Parse(gearType,"Pot")]);sys.SlowWorld(drw);
          Observe(F()==f0&&!drw.GroundItems.All.Any(x=>x.Item.Record=="900032-CoastalFisheries.mod"),"Ambiguous duplicate after native save reload gives no fish and cleans orphan props");
        }
        foreach(bool viaClick in new[]{true,false}){
          var rs=StandardSystems.Build(data,shore,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;
          using var bw=new World(new WorldSettings{Seed=176},shore,rs);active=bw;
          var file=SaveGame.Load(potSave);SaveLoader.Load(bw,file,data,new SaveLoadOptions{Appearances=appearances});
          bw.Weather=new NeutralWeather();host.RestoreSaveData(bw,file.ModData);bw.TellReady(true);
          var sys=bw.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          var h=bw.Squads.Find(bw.Player.Squad)!.Leader;var i=bw.Characters.Cold(h.Slot)!.Inventory!;
          var kit=i.All().Single(x=>x.Record==Pot);int FishCount()=>i.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity);
          var original=bw.GroundItems.All.Single(x=>x.Item.Record=="900032-CoastalFisheries.mod");int f0=FishCount();
          bw.GameHours=17.1;
          if(viaClick)Click(bw,h,kit,i);else sys.SlowWorld(bw);
          Observe(bw.GroundItems.Find(original.Id)!=null&&FishCount()==f0,"After reload, first observation leaves genuine pending pot and quota unchanged; click="+viaClick);
          var recaptured=new Dictionary<string,byte[]>();host.CaptureSaveData(bw,recaptured);
          Observe(recaptured[Mod].SequenceEqual(file.ModData[Mod]),"One-time runtime rebind preserves exact saved stock/quota/pot bytes; click="+viaClick);
          bw.GroundItems.Take(original.Id);int duplicate=bw.GroundItems.Place(data.Items.Create("900032-CoastalFisheries.mod",1,0)!,original.Position,0,null,bw.Player.Faction);
          Observe(original.Id!=duplicate,"Native replaced pot marker acquired different identity");
          bw.GameHours=20.3;Click(bw,h,kit,i);sys.SlowWorld(bw);
          Console.WriteLine($"REBIND click={viaClick} old={original.Id} new={duplicate} before={f0} after={FishCount()} remains={bw.GroundItems.Find(duplicate)!=null}");
          Observe(FishCount()==f0&&!bw.GroundItems.All.Any(x=>x.Item.Record=="900032-CoastalFisheries.mod"),"After first reload observation, replaced marker cannot be adopted or generate fish; click="+viaClick);
        }
        using(var many=TestWorld(shore,new NeutralWeather())){
          var h=many.Squads.Find(many.Player.Squad)!.Leader;many.Characters.Place(h.Slot,new Vector3(6,105,20),0);
          var original=many.Characters.Cold(h.Slot)!;
          var sys=many.Systems.OfType<ITickSystem>().Single(x=>x.GetType().FullName=="CoastalFisheries.FisherySystem");
          var workers=new List<(CharacterId id,Inventory inv,ItemInstance kit)>();
          CharacterId Spawn(float z){var c=new CharacterCold{IsPlayer=true,Faction=original.Faction,Race=original.Race,Medical=new MedicalState(original.Medical!.Parts.Select(p=>new HealthPart(p.Template,p.HitWeight,p.BaseHp){Flesh=p.MaxHp})){Blood=100},Inventory=new Inventory()};return many.Characters.Spawn(new CharacterHot{Alive=true,Position=new Vector3(6,105,z)},c,many.Tick);}
          for(int n=0;n<4;n++){var id=n==0?h:Spawn(20+10*n);var inventory=many.Characters.Cold(id.Slot)!.Inventory!;var gear=data.Items.Create(Net,1,0)!;
            if(!inventory.Add(gear))throw new InvalidOperationException("multi actor fixture kit does not fit");workers.Add((id,inventory,gear));}
          int Total()=>workers.Sum(w=>w.inv.All().Where(x=>x.Record is Thin or Grand).Sum(x=>x.Quantity));
          int startCount=Total();many.GameHours=3;foreach(var w in workers)Click(many,w.id,w.kit,w.inv);
          Observe(many.GroundItems.All.Count(x=>x.Item.Record==NetProp)==4,"Actual native quick-move starts four separate nets on one bank without overlapping props");
          many.GameHours=5.6;sys.SlowWorld(many);
          Observe(Total()==startCount+5&&!many.GroundItems.All.Any(x=>x.Item.Record==NetProp),"Four simultaneous native nets share a single five-fish local stock and clean all four props");
          var firstPot=data.Items.Create(Pot,1,0)!;var secondPot=data.Items.Create(Pot,1,0)!;
          if(!workers[0].inv.Add(firstPot)||!workers[1].inv.Add(secondPot))throw new InvalidOperationException("multi pot inventory full");
          many.GameHours=11;Click(many,workers[0].id,firstPot,workers[0].inv);Click(many,workers[1].id,secondPot,workers[1].inv);
          Observe(many.GroundItems.All.Count(x=>x.Item.Record=="900032-CoastalFisheries.mod")==1,"Two native quick-move pot attempts in same water cell allow only first");
        }
        foreach(var (id,optionCount) in new[]{("900010-CoastalFisheries.mod",3),("900012-CoastalFisheries.mod",6)}){
          var rec=db.Find(id)!;var machine=MachineData.From(db,rec);
          Observe(machine is {Function:10,IsCrafting:true,Operable:true}&&machine.Craft!.Options.Count==optionCount,"Native FCS resolves real craft station and all "+optionCount+" options "+id);
          using var cw=TestWorld(shore,new NeutralWeather());
          var production=cw.SystemOf<ProductionSystem>()!;
          var site=new BuildSite{Id="cf-craft-"+id,Record=id,Position=new(25,105,25),Owner=cw.Player.Faction,Complete=true,Progress=1,Target=1,Materials=[]};cw.Buildings.Add(site);
          var m=production.Ensure(cw,site);
          Observe(m!=null,"Native ProductionSystem instantiates real owned craft station "+id);
          if(machine?.Craft is not null)foreach(var opt in machine.Craft.Options){var item=db.Find(opt.Item)!;var refs=item.GetReferences("ingredients");Observe(refs.Count>0&&refs.All(x=>db.Find(x.TargetStringId)!=null&&x.Values.Value0>0),"Native actual recipe has positive resolved inputs "+item.Name);}
        }
        var market=new Market(data,177);
        foreach(string markerRecord in new[]{NetProp,"900032-CoastalFisheries.mod"}){var mi=data.Items.Create(markerRecord,1,0)!;Observe(market.UnitPrice(mi,true,Trader.None,bank.Player.Faction)==0,"Temporary marker has no market sale value: "+markerRecord);}
        foreach(string rec in new[]{Thin,Grand,"50518-Newwworld.mod",Bait,"584-gamedata.base","42159-gamedata.base","2292-gamedata.base","1914-gamedata.base","1913-gamedata.base","42304-changes_otto.mod","42307-changes_otto.mod","42309-changes_otto.mod",Rod,Net,Pot,"900004-CoastalFisheries.mod","900005-CoastalFisheries.mod","900006-CoastalFisheries.mod","900007-CoastalFisheries.mod","900008-CoastalFisheries.mod","900009-CoastalFisheries.mod","43955-rebirth.mod","43959-rebirth.mod","43961-rebirth.mod"}){
          var item=data.Items.Create(rec,1,0);var info=data.Items.Info(rec);
          if(item is null||info is null){Console.WriteLine($"ECON missing {rec}");continue;}
          var vals=string.Join(",",info.GetType().GetProperties().Where(p=>p.Name.Contains("Price",StringComparison.OrdinalIgnoreCase)||p.Name.Contains("Value",StringComparison.OrdinalIgnoreCase)).Select(p=>p.Name+"="+p.GetValue(info)));
          Console.WriteLine($"ECON {rec} charges={item.Charges:R} nutrition={item.Nutrition:R} mass={item.Weight:R} neutralBuy={market.UnitPrice(item,false,Trader.None,bank.Player.Faction)} neutralSell={market.UnitPrice(item,true,Trader.None,bank.Player.Faction)} {vals}");
        }
        Console.WriteLine($"PASS {checks} baseline checks; {extraChecks-extraFailures}/{extraChecks} extra checks");if(extraFailures!=0)throw new InvalidOperationException($"{extraFailures} extra regression failures");
        World Open(string? load=null){var systems=StandardSystems.Build(data,walk,new StandardSystemOptions{SynchronousPaths=true,Extensions=host.Simulation,Population=new PopulationSettings{Background=false}}).Systems;var w=new World(new WorldSettings{Seed=175},walk,systems);active=w;if(load is null)systems.OfType<PopulationSystem>().Single().StartPlayer(w,start);else{var file=SaveGame.Load(load);SaveLoader.Load(w,file,data,new SaveLoadOptions{Appearances=appearances});host.RestoreSaveData(w,file.ModData);}w.TellReady(load is not null);return w;}
    }
    sealed class AcidGroundWeather : IWeatherSource{
        public WeatherHere? At(float x,float z)=>new(default,0,x>=0?1:0,0,0,0);
        public IReadOnlyList<WeatherAffectZone> Zones=>[];
        public IReadOnlyList<WeatherRegionSnapshot> Regions=>[];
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


