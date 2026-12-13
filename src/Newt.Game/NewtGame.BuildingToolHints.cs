using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private string? BuildingToolEconomyHint()
    {
        if (CurrentToolCategory is not ToolCategory.BuildingTools) return null;
        if(TerraformToolKind(CurrentTool) is {} terraforming)return $"Free | {TerraformBuildingEffect(terraforming)} | R remove";
        ApeStructureKind? kind = CurrentTool switch
        {
            WorldTool.Farm => ApeStructureKind.Farm,
            WorldTool.LumberCamp => ApeStructureKind.LumberCamp,
            WorldTool.Market => ApeStructureKind.Market,
            WorldTool.Harbor => ApeStructureKind.NavalDistrict,
            WorldTool.ResidentialDistrict => ApeStructureKind.ResidentialDistrict,
            WorldTool.MilitaryDistrict => ApeStructureKind.MilitaryDistrict,
            WorldTool.Library => ApeStructureKind.Library,
            _ => null,
        };
        if (kind is not { } building) return "Free | Base 0/min";
        var wood = SimulationWorld.GetApeStructureWoodCost(building);
        var food = SimulationWorld.GetApeStructureFoodCost(building);
        var wealth = SimulationWorld.GetApeStructureWealthCost(building);
        var cost = string.Join(" ", new[] { wood > 0 ? $"{wood}W" : "", food > 0 ? $"{food}F" : "", wealth > 0 ? $"{wealth}$" : "" }
            .Where(text => text.Length > 0));
        var mouse = Microsoft.Xna.Framework.Input.Mouse.GetState();
        var tile = ScreenToWorld(mouse.X, mouse.Y);
        var output = _world.GetPlayerBuildingBaseOutputPerMinute(building, tile);
        var extraWood = _world.GetPlayerBuildingBaseWoodOutputPerMinute(building, tile);
        var resource = building is ApeStructureKind.Farm ? "F" : building is ApeStructureKind.LumberCamp ? "W" : "$";
        if (building is ApeStructureKind.Library) return $"Cost {cost} | Upkeep {SimulationWorld.ApeLibraryUpkeepPerMinute}$/min";
        return $"Cost {(cost.Length > 0 ? cost : "0")} | Base {output:0.#}{(output > 0 ? resource : "")}{(extraWood > 0 ? $"+{extraWood:0.#}W" : "")}/min";
    }
}
