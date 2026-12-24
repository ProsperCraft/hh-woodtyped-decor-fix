using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ProsperCraft.HHWoodtypedDecorFix;

/// <summary>
/// Vanilla scroll racks, bookshelves and antler mounts (BlockShapeMaterialFromAttributes) keep their "type" and
/// "material" on the block entity and only receive them from the item stack when a player places one
/// (BEBehaviorShapeMaterialFromAttributes.OnBlockPlaced). Blocks set directly with SetBlock, as Hearth &amp; Hold 0.11.2
/// does for village furniture, get neither: no mesh is built (Init() needs a type), the default shape renders with an
/// unresolved {material} texture (white with a red ?), and breaking one drops an item without a wood.
/// This server-only fix fills in the missing values when such a block entity initialises (chunk load or placement),
/// saves them with the block, and sends them to clients, which then build the normal mesh.
/// </summary>
public sealed class FixSystem : ModSystem
{
    public const string HarmonyId="prospercraft.hhwoodtypeddecorfix";
    internal static FixSystem? Instance;
    static readonly FieldInfo? TypesField=AccessTools.Field(typeof(BlockShapeMaterialFromAttributes),"types");
    static readonly FieldInfo? MaterialsField=AccessTools.Field(typeof(BlockShapeMaterialFromAttributes),"materials");
    static readonly PropertyInfo? MaterialProperty=AccessTools.Property(typeof(BEBehaviorShapeMaterialFromAttributes),"Material");

    ICoreServerAPI sapi=null!;
    Harmony? harmony;
    FixConfig config=new();
    readonly HashSet<BlockPos> queued=new();
    int repaired, reported;
    long listener;

    public override bool ShouldLoad(EnumAppSide side) => side==EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi=api;
        try { config=api.LoadModConfig<FixConfig>("HHWoodtypedDecorFix.json") ?? new(); } catch(Exception ex) { api.Logger.Warning("[HHWoodFix] Bad config, using defaults: {0}",ex.Message); config=new(); }
        api.StoreModConfig(config,"HHWoodtypedDecorFix.json");
        if(TypesField==null || MaterialsField==null || MaterialProperty?.SetMethod==null)
        {
            api.Logger.Error("[HHWoodFix] This game version changed the wood-typed decor code; the fix is disabled.");
            return;
        }
        Instance=this;
        harmony=new Harmony(HarmonyId);
        harmony.Patch(AccessTools.Method(typeof(BEBehaviorShapeMaterialFromAttributes),nameof(BEBehaviorShapeMaterialFromAttributes.Initialize)),
            postfix:new HarmonyMethod(typeof(FixSystem),nameof(InitializePostfix)));
        listener=api.Event.RegisterGameTickListener(_=>Report(),60000);
        api.Logger.Notification("[HHWoodFix] Active: missing type/wood on wood-typed decor will be filled in (default wood '{0}').",config.DefaultMaterial);
    }

    static void InitializePostfix(BEBehaviorShapeMaterialFromAttributes __instance,ICoreAPI api)
    {
        if(api.Side!=EnumAppSide.Server || Instance is not { } fix) return;
        try { fix.Consider(__instance); }
        catch(Exception ex) { api.Logger.Warning("[HHWoodFix] Check failed at {0}: {1}",__instance.Pos,ex.Message); }
    }

    void Consider(BEBehaviorShapeMaterialFromAttributes behavior)
    {
        if(Plan(behavior)==null) return;
        var pos=behavior.Pos.Copy();
        // Initialize runs while the chunk is still being set up; apply on the next tick, on the main thread.
        if(!queued.Add(pos)) return;
        sapi.Event.RegisterCallback(_=>{ queued.Remove(pos); Apply(pos); },0);
    }

    (string Type,string Material)? Plan(BEBehaviorShapeMaterialFromAttributes behavior)
    {
        if(behavior.Block is not BlockShapeMaterialFromAttributes block) return null;
        var types=TypesField!.GetValue(block) as string[] ?? [];
        var materials=MaterialsField!.GetValue(block) as string[] ?? [];
        return FixRules.Repair(behavior.Type,behavior.Material,types,materials,config.DefaultMaterial);
    }

    void Apply(BlockPos pos)
    {
        var be=sapi.World.BlockAccessor.GetBlockEntity(pos);
        if(be?.GetBehavior<BEBehaviorShapeMaterialFromAttributes>() is not { } behavior || Plan(behavior) is not { } plan) return;
        string? oldType=behavior.Type, oldMaterial=behavior.Material;
        behavior.Type=plan.Type;
        MaterialProperty!.SetValue(behavior,plan.Material);
        be.MarkDirty(true);
        repaired++;
        if(repaired<=config.LogFirstRepairs)
            sapi.Logger.Notification("[HHWoodFix] {0} at {1}: type {2} -> {3}, wood {4} -> {5}.",be.Block.Code,pos,oldType ?? "(none)",plan.Type,oldMaterial ?? "(none)",plan.Material);
    }

    void Report()
    {
        if(repaired==reported) return;
        sapi.Logger.Notification("[HHWoodFix] Filled in {0} wood-typed decor block(s) so far.",repaired);
        reported=repaired;
    }

    public override void Dispose()
    {
        if(listener!=0) sapi?.Event.UnregisterGameTickListener(listener);
        harmony?.UnpatchAll(HarmonyId);
        if(ReferenceEquals(Instance,this)) Instance=null;
        base.Dispose();
    }
}
