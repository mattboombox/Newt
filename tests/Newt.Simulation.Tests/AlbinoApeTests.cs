using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class AlbinoApeTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeWarrior)]
    public void AlbinoParentsHaveAlbinoOffspring(CritterSpecies role)
    {
        var world = new SimulationWorld(24, 24, Terrain.Plains, 42)
            { SeasonsEnabled = false, NaturalEventsEnabled = false };
        for (var y = 0; y < world.Height; y++) for (var x = 0; x < world.Width; x++)
        { world.SetBiome(new(x, y), Biome.Grassland); world.SetTemperature(new(x, y), 0.6f); }
        var home = new GridPosition(8, 8); Assert.True(world.TrySpawnTestApeVillage(home));
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
            world.RemoveCritterAt(critter.Position);
        var parent = world.AddCritter(role, new(8, 9));
        Assert.True(world.TryAssignApeToVillage(parent, home));
        if (!world.IsAlbinoApe(parent)) Assert.True(world.TryCycleCritterSpriteAt(new(8, 9)));
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = CritterNutritions.Get(role).ReproductionThreshold;
        var movement = (long[])typeof(SimulationWorld).GetField("_nextMovementTicks", Private)!.GetValue(world)!;
        movement[0] = long.MaxValue;
        world.AdvanceOneTick();
        var babies = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).Where(c => c.Id != parent).ToArray();
        Assert.NotEmpty(babies);
        Assert.All(babies, baby => Assert.True(baby.IsAlbinoApe));
    }
    private static object? Call(SimulationWorld world,string name,params object[] args)=>typeof(SimulationWorld).GetMethod(name,Private)!.Invoke(world,args);
    private static (SimulationWorld World,CritterId Id) Create(CritterSpecies species=CritterSpecies.Ape)
    {
        var world=new SimulationWorld(16,16,Terrain.Plains,42){NaturalEventsEnabled=false};
        var rare=Enumerable.Range(1,1000000).First(id=>SimulationWorld.RollsAlbinoApe(world.Seed,new(id)));
        typeof(SimulationWorld).GetField("_nextCritterId",Private)!.SetValue(world,rare);
        return(world,world.AddCritter(species,new(8,8)));
    }
    [Fact]
    public void ChanceIsAboutOneInOneThousandAndStableForTheSeed()
    {
        var count=Enumerable.Range(1,1400000).Count(id=>SimulationWorld.RollsAlbinoApe(42,new(id)));
        Assert.InRange(count,1250,1550);
        var (world,id)=Create();Assert.True(world.IsAlbinoApe(id));Assert.True(world.GetCritter(0).IsAlbinoApe);
        Assert.True(SimulationWorld.RollsAlbinoApe(world.Seed,id));
        Assert.Equal(1000,SimulationWorld.AlbinoApeRarity);
    }
    [Fact]
    public void AlbinoAppearanceDoesNotRestrictAnyApeJob()
    {
        foreach(var role in new[]{CritterSpecies.ApeLumberjack,CritterSpecies.ApeSailor,CritterSpecies.ApeFarmer,CritterSpecies.ApeWarrior,
            CritterSpecies.ApeScholar,CritterSpecies.ApeChieftain,CritterSpecies.ApeKing,CritterSpecies.ApeQueen,
            CritterSpecies.ApeLudditePriest,CritterSpecies.ApeBishop,CritterSpecies.ApeRoyalGuard,CritterSpecies.ApeBomber,CritterSpecies.ApeTrader})
        {
            var (world,id)=Create();
            Assert.True((bool)Call(world,"CanRecruitApeForRole",0,role)!);
            Call(world,"ChangeCritterSpecies",0,role,true,true);
            Assert.Equal(role,world.GetCritter(0).Species);Assert.True(world.IsAlbinoApe(id));
            Call(world,"ChangeCritterSpecies",0,CritterSpecies.Ape,true,false);
            Assert.True(world.GetCritter(0).IsAlbinoApe);
        }
    }
    [Fact]
    public void VariantSurvivesTransferAndCleanupDoesNotAffectOtherApes()
    {
        var (world,id)=Create();var destination=new SimulationWorld(16,16,Terrain.Plains,99);
        Assert.True(world.TryPickUpCritter(new(8,8),out _));
        Assert.True(world.TryTransferHeldCritterTo(destination,id,new(8,8),out var moved));
        Assert.True(destination.IsAlbinoApe(moved));Assert.False(world.IsAlbinoApe(id));
        Assert.True(destination.RemoveCritterAt(new(8,8)));Assert.False(destination.IsAlbinoApe(moved));
    }
    [Fact]
    public void DiseaseStillTransformsRareApesAndCureRestoresTheirAppearance()
    {
        var (world,id)=Create();
        Call(world,"ChangeCritterSpecies",0,CritterSpecies.UndeadApe,false,false);
        Assert.Equal(CritterSpecies.UndeadApe,world.GetCritter(0).Species);Assert.True(world.IsAlbinoApe(id));
        world.CastMagicSpell(new(8,8),WaveKind.Cure,0);
        Assert.Equal(CritterSpecies.Ape,world.GetCritter(0).Species);Assert.True(world.IsAlbinoApe(id));
    }
    [Fact]
    public void VillageCanHireItsOnlyAlbinoResidentAsAFarmer()
    {
        var (world,id)=Create();var home=new GridPosition(4,4);var farm=new GridPosition(5,4);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(home));
        foreach(var resident in Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).ToArray())
            if(resident.Id!=id)world.RemoveCritterAt(resident.Position);
        Assert.True(world.TryAssignApeToVillage(id,home));
        Assert.True(world.TryPlaceApeBuilding(farm,ApeStructureKind.Farm));
        Call(world,"TryAssignLoneApeFarmer",home.Y*world.Width+home.X);
        Assert.True(world.TryGetCritter(id,out var farmer));
        Assert.Equal(CritterSpecies.ApeFarmer,farmer.Species);Assert.True(farmer.IsAlbinoApe);
        Assert.True(world.IsApeStructureStaffed(farm));
    }

    [Fact]
    public void AlbinoBarbariansCanBecomePiratesFightersVeteransAndChiefs()
    {
        var (world,id)=Create();var camp=new GridPosition(4,4);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        Assert.True(world.TryAssignApeToVillage(id,camp));
        var indices=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_critterIndicesById",Private)!.GetValue(world)!;
        var index=indices[id.Value];
        Assert.True((bool)Call(world,"CanRecruitApeForRole",index,CritterSpecies.ApeSailor)!);
        Assert.True((bool)Call(world,"CanRecruitApeForRole",index,CritterSpecies.ApeWarrior)!);
        Assert.True((bool)Call(world,"CanRecruitApeForRole",index,CritterSpecies.ApeChieftain)!);
        Call(world,"ChangeCritterSpecies",index,CritterSpecies.ApeSailor,true,true);
        Assert.True(world.TryGetCritter(id,out var pirate));Assert.Equal(CritterSpecies.ApeSailor,pirate.Species);Assert.True(pirate.IsAlbinoApe);
        world.SetSurfaceWater(pirate.Position,SurfaceWaterKind.River);
        Assert.True(world.IsApePirate(id));
        var kills=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_warriorCombatKills",Private)!.GetValue(world)!;
        kills[id.Value]=5;
        Assert.True(world.TryGetCritter(id,out var veteran));Assert.True(veteran.IsVeteranWarrior);Assert.True(veteran.IsAlbinoApe);
        Call(world,"ChangeCritterSpecies",index,CritterSpecies.ApeWarrior,true,true);
        Assert.True(world.TryGetCritter(id,out var fighter));Assert.Equal(CritterSpecies.ApeWarrior,fighter.Species);Assert.True(fighter.IsAlbinoApe);Assert.True(fighter.IsVeteranWarrior);
        Call(world,"ChangeCritterSpecies",index,CritterSpecies.ApeChieftain,true,true);
        Assert.True(world.TryGetCritter(id,out fighter));Assert.Equal(CritterSpecies.ApeChieftain,fighter.Species);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlbinoCiviliansFightOnBothSidesAndReturnToCivilianRoles(bool bloodWar)
    {
        var world=WarWorld();var first=new GridPosition(10,10);var second=new GridPosition(50,10);
        var rare=new[]{first,second}.Select(home=>Enumerable.Range(0,world.CritterCount).Select(world.GetCritter)
            .First(ape=>world.GetApeHomeVillage(ape.Id)==home).Id).ToArray();
        var variants=(HashSet<int>)typeof(SimulationWorld).GetField("_albinoApes",Private)!.GetValue(world)!;
        foreach(var id in rare)variants.Add(id.Value);
        Assert.True(WarTestSetup.StartFundedWar(world,first,second,bloodWar));
        for(var side=0;side<rare.Length;side++)
        {
            Assert.True(world.TryGetCritter(rare[side],out var fighter));Assert.Equal(CritterSpecies.ApeWarrior,fighter.Species);Assert.True(fighter.IsAlbinoApe);
            Assert.True(world.TryGetApeWarSide(rare[side],out var attacking));Assert.Equal(side==0,attacking);
        }
        Assert.True(world.TryStopApeWar(first));
        foreach(var id in rare)
        {
            Assert.True(world.TryGetCritter(id,out var civilian));Assert.Equal(CritterSpecies.Ape,civilian.Species);Assert.True(civilian.IsAlbinoApe);
        }
    }
    [Fact]
    public void AlbinoCiviliansCanParticipateInCivilWars()
    {
        var world=WarWorld();var home=new GridPosition(10,10);
        var id=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).First(ape=>world.GetApeHomeVillage(ape.Id)==home).Id;
        ((HashSet<int>)typeof(SimulationWorld).GetField("_albinoApes",Private)!.GetValue(world)!).Add(id.Value);
        Assert.True(world.TryStartApeCivilWar(home));Assert.True(world.TryGetApeWarSide(id,out _));
        Assert.True(world.TryGetCritter(id,out var fighter));Assert.Equal(CritterSpecies.ApeWarrior,fighter.Species);Assert.True(fighter.IsAlbinoApe);
    }
    private static SimulationWorld WarWorld()
    {
        var world=new SimulationWorld(80,40,Terrain.Plains,42){NaturalEventsEnabled=false,SeasonsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(new(10,10)));Assert.True(world.TrySpawnTestApeVillage(new(50,10)));
        return world;
    }

    [Fact]
    public void AltSpriteCyclesApeAppearanceWithoutChangingStatsAndHonorsManualChoice()
    {
        var (world,id)=Create();var before=world.GetCritter(0);
        Assert.True(world.TryCycleCritterSpriteAt(before.Position));Assert.False(world.IsAlbinoApe(id));
        Call(world,"RegisterAlbinoApe",id,CritterSpecies.Ape);Assert.False(world.IsAlbinoApe(id));
        Assert.True(world.TryCycleCritterSpriteAt(before.Position));Assert.True(world.IsAlbinoApe(id));
        var after=world.GetCritter(0);Assert.Equal(before.Energy,after.Energy);Assert.Equal(before.Species,after.Species);Assert.Equal(before.CombatKills,after.CombatKills);
        Assert.False(world.TryCycleCritterSpriteAt(new(0,0)));
    }
    [Fact]
    public void AltSpriteFlipsCustodianAgeAppearanceWithoutChangingActualAgeOrEnergy()
    {
        var world=new SimulationWorld(16,16,Terrain.Plains);var id=world.AddCritter(CritterSpecies.Custodian,new(8,8));
        var created=(Dictionary<int,long>)typeof(SimulationWorld).GetField("_custodianCreatedTicks",Private)!.GetValue(world)!;
        var birth=created[id.Value];var energy=world.GetCritter(0).Energy;
        Assert.False(world.GetCritter(0).IsAncientCustodian);
        Assert.True(world.TryCycleCritterSpriteAt(new(8,8)));Assert.True(world.GetCritter(0).IsAncientCustodian);
        Assert.True(world.TryCycleCritterSpriteAt(new(8,8)));Assert.False(world.GetCritter(0).IsAncientCustodian);
        Assert.Equal(birth,created[id.Value]);Assert.Equal(energy,world.GetCritter(0).Energy);
    }
    [Fact]
    public void ManualAppearanceSurvivesInterworldTransfer()
    {
        var (source,id)=Create();source.TryCycleCritterSpriteAt(new(8,8));
        var destination=new SimulationWorld(16,16,Terrain.Plains,99);
        source.TryPickUpCritter(new(8,8),out _);
        Assert.True(source.TryTransferHeldCritterTo(destination,id,new(8,8),out var arrived));
        Assert.False(destination.IsAlbinoApe(arrived));Call(destination,"RegisterAlbinoApe",arrived,CritterSpecies.Ape);Assert.False(destination.IsAlbinoApe(arrived));
    }
    [Fact]
    public void MilitaryDistrictCanRecruitAnAlbinoIntoItsStandingArmy()
    {
        var world=WarWorld();var home=new GridPosition(10,10);
        var residents=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Where(ape=>world.GetApeHomeVillage(ape.Id)==home).ToArray();
        var variants=(HashSet<int>)typeof(SimulationWorld).GetField("_albinoApes",Private)!.GetValue(world)!;
        foreach(var ape in residents)variants.Add(ape.Id.Value);
        var district=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .Where(tile=>!world.IsOccupied(tile) && world.GetApeStructure(tile) is null && Math.Abs(tile.X-home.X)+Math.Abs(tile.Y-home.Y)<=3)
            .OrderBy(tile=>Math.Abs(tile.X-home.X)+Math.Abs(tile.Y-home.Y)).First();
        WarTestSetup.Fund(world);
        Assert.True(world.TryPlaceApeBuilding(district,ApeStructureKind.MilitaryDistrict));
        Call(world,"TryRecruitApeWarrior",home.Y*world.Width+home.X,district.Y*world.Width+district.X);
        Assert.Contains(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),ape=>ape.IsAlbinoApe && ape.Species is CritterSpecies.ApeWarrior);
    }
    [Theory]
    [InlineData(PlagueKind.Plague)] [InlineData(PlagueKind.Zombie)] [InlineData(PlagueKind.Vampire)] [InlineData(PlagueKind.Mega)]
    public void AlbinoAppearanceAddsNoPlagueImmunity(PlagueKind plague)
    {
        var (albino,id)=Create();var (normal,normalId)=Create();normal.TryCycleCritterSpriteAt(new(8,8));
        var susceptible=(id.Value+1)%2;
        Assert.True(albino.TryInfectApeAt(new(8,8),plague,susceptible));
        Assert.True(normal.TryInfectApeAt(new(8,8),plague,susceptible));
        for(var step=0;step<400;step++){albino.AdvanceOneTick();normal.AdvanceOneTick();}
        Assert.Equal(albino.TryGetCritter(id,out var rare),normal.TryGetCritter(normalId,out var ordinary));
        Assert.Equal(ordinary.Species,rare.Species);Assert.Equal(ordinary.Energy,rare.Energy);Assert.Equal(ordinary.Plague,rare.Plague);
    }
    [Fact]
    public void AlbinoAppearanceDoesNotPreventRadiationOrThinAtmosphereDamage()
    {
        var (world,id)=Create();var energy=world.GetCritter(0).Energy;
        world.SetAtmosphere(AtmosphereKind.Thin);world.AddNuclearContamination(new(8,8),100);
        for(var tick=0;tick<5*SimulationWorld.TicksPerSecond;tick++)
        {
            Call(world,"DrainRadiationEnergy",0);Call(world,"DrainAtmosphereEnergy",0);
        }
        Assert.True(world.GetCritter(0).Energy<energy);Assert.True(world.IsAlbinoApe(id));
    }

    [Fact]
    public void UndeadApesSupportNaturalAlbinoAppearanceAndTheAltTool()
    {
        var (world,id)=Create(CritterSpecies.UndeadApe);
        Assert.True(world.GetCritter(0).IsAlbinoApe);
        Assert.True(world.TryCycleCritterSpriteAt(new(8,8)));
        Assert.False(world.IsAlbinoApe(id));
        Assert.True(world.TryCycleCritterSpriteAt(new(8,8)));
        Assert.True(world.IsAlbinoApe(id));
    }

    [Fact]
    public void OtherApeRolesDoNotRollTheVariantAtCreation()
    {
        var (world,id)=Create(CritterSpecies.ApeScholar);
        Assert.False(world.IsAlbinoApe(id));
    }
}
