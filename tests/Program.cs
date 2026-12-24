using System.Reflection;
using HarmonyLib;
using ProsperCraft.HHWoodtypedDecorFix;
using Vintagestory.GameContent;

int checks=0;
void Check(bool ok,string label){ checks++; if(!ok) throw new Exception("FAILED: "+label); }
string[] types=["normal"];
string[] woods=["oak","birch","pine","aged","veryaged"];

// What Hearth & Hold leaves behind: nothing set.
Check(FixRules.Repair(null,null,types,woods,"oak")==("normal","oak"),"missing type and wood are filled in");
Check(FixRules.Repair("","",types,woods,"oak")==("normal","oak"),"empty strings count as missing");
// Player-placed blocks are never touched.
Check(FixRules.Repair("normal","birch",types,woods,"oak")==null,"valid blocks are left alone");
// Only the broken half changes.
Check(FixRules.Repair("normal",null,types,woods,"oak")==("normal","oak"),"existing valid type kept");
Check(FixRules.Repair(null,"pine",types,woods,"oak")==("normal","pine"),"existing valid wood kept");
// Unknown values (e.g. a wood from a removed mod) also render missing, so they are repaired.
Check(FixRules.Repair("normal","ghostwood",types,woods,"oak")==("normal","oak"),"unknown wood replaced");
Check(FixRules.Repair("weird","birch",types,woods,"oak")==("normal","birch"),"unknown type replaced");
// Preferred wood must exist on the block, else the first one is used.
Check(FixRules.Repair(null,null,types,woods,"redwood")==("normal","oak"),"preferred wood falls back to the block's first wood");
Check(FixRules.Repair(null,null,types,woods,"aged")==("normal","aged"),"configured wood honoured");
Check(FixRules.Repair(null,null,[],woods,"oak")==null && FixRules.Repair(null,null,types,[],"oak")==null,"no lists means no guess");

// The private game members the fix relies on still exist in this game version.
Check(AccessTools.Field(typeof(BlockShapeMaterialFromAttributes),"types")?.FieldType==typeof(string[]),"BlockShapeMaterialFromAttributes.types exists");
Check(AccessTools.Field(typeof(BlockShapeMaterialFromAttributes),"materials")?.FieldType==typeof(string[]),"BlockShapeMaterialFromAttributes.materials exists");
var material=AccessTools.Property(typeof(BEBehaviorShapeMaterialFromAttributes),"Material");
Check(material?.SetMethod!=null && material.PropertyType==typeof(string),"Material has a (private) setter");
Check(typeof(BEBehaviorShapeMaterialFromAttributes).GetProperty("Type")?.SetMethod?.IsPublic==true,"Type is publicly settable");

// The Harmony patch installs on the real game method and can be removed again.
var harmony=new Harmony("test."+FixSystem.HarmonyId);
var target=AccessTools.Method(typeof(BEBehaviorShapeMaterialFromAttributes),nameof(BEBehaviorShapeMaterialFromAttributes.Initialize));
harmony.Patch(target,postfix:new HarmonyMethod(typeof(FixSystem),"InitializePostfix"));
Check(Harmony.GetPatchInfo(target)?.Postfixes.Any(p=>p.owner==harmony.Id)==true,"postfix installed on Initialize");
harmony.UnpatchAll(harmony.Id);
Check(Harmony.GetPatchInfo(target)?.Postfixes.Any(p=>p.owner==harmony.Id)!=true,"postfix removed");

Console.WriteLine($"PASS: {checks} checks (repair rules, game member signatures, real Harmony patch).");
