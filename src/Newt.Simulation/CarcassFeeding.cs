namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public static bool CanEatCarcasses(CritterSpecies species)=>IsLivingApe(species) || species is
        CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or
        CritterSpecies.Worm or CritterSpecies.EarthWorm or CritterSpecies.Trilobite or
        CritterSpecies.SeaScorpion or CritterSpecies.Nautilus or CritterSpecies.Fish or
        CritterSpecies.Squid or CritterSpecies.Newt or CritterSpecies.Snail or CritterSpecies.MegaSlug or
        CritterSpecies.Crab or CritterSpecies.Therapsid or CritterSpecies.Wolf or CritterSpecies.Dog or
        CritterSpecies.MegaSpider or CritterSpecies.MegaToad or CritterSpecies.Monkey;

    private bool CanCritterEatCarcasses(int index)=>CanEatCarcasses(_species[index]) &&
        (!(IsLivingApe(_species[index]) || _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) ||
            !_apeVillageHomes.ContainsKey(_critterIds[index].Value));

    private bool HasOrdinaryCarcassNutrition(CritterSpecies species,int tile)=>CanEatCarcasses(species) &&
        _ordinaryCarcassNutrition[tile]>0 && _depositedTileNutrition[tile]>0;

    private bool HasEdibleDepositedNutrition(CritterSpecies species,int tile)=>
        _depositedTileNutrition[tile]>(CanEatCarcasses(species)?0:Math.Min(_ordinaryCarcassNutrition[tile],_depositedTileNutrition[tile]));
}
