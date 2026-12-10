using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace SurgeryContextMenus
{
    public static class SurgeryContextMenusUtility
    {
        public static Thing cachedSelThing = null;
        private static bool surgeryMode = false;
        public static bool SurgeryMode { 
            get { return surgeryMode; }
            set { 
                if(surgeryMode != value && value)
                    CachePawn(cachedSelThing, true);
                surgeryMode = value;
            } 
        }
        public static bool cachedShouldAllowOperations = false;
        public static HashSet<BodyPartRecord> cachedBodyParts = new HashSet<BodyPartRecord>();
        public static HashSet<HediffDef> cachedHediffs = new HashSet<HediffDef>();
        public static void CachePawn(Thing SelThing, bool force = false)
        {
            if(cachedSelThing == SelThing && !force) 
                return;
            //
            cachedSelThing = SelThing;
            if (cachedSelThing == null) SurgeryMode = false;

            var pawn = cachedSelThing as Pawn;
            if (pawn == null && cachedSelThing is Corpse corpse)
                pawn = corpse.InnerPawn;
            //opy-paste~ from ITab_Pawn_Health.ShouldAllowOperations
            cachedShouldAllowOperations =
                pawn != null
                && !pawn.Dead
                && SelThing.def.AllRecipes.Any((RecipeDef x) => x.AvailableNow && x.AvailableOnNow(pawn, null))
                && (!pawn.IsMutant || pawn.mutant.Def.entitledToMedicalCare)
                && (pawn.Faction == Faction.OfPlayer
                    || pawn.IsPrisonerOfColony
                    || pawn.HostFaction == Faction.OfPlayer && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving)
                    || ((!pawn.RaceProps.IsFlesh || pawn.Faction == null || !pawn.Faction.HostileTo(Faction.OfPlayer)) && (!pawn.RaceProps.Humanlike && pawn.Downed))
                   );
            //
            cachedBodyParts.Clear();
            cachedHediffs.Clear();

            if (!cachedShouldAllowOperations) return;

            foreach (RecipeDef recipeDef in pawn.def.AllRecipes)
            {
                if (!recipeDef.AvailableNow) continue;
                AcceptanceReport report = recipeDef.Worker.AvailableReport(pawn, null);
                if (!report.Accepted && report.Reason.NullOrEmpty()) continue;
                IEnumerable<ThingDef> enumerable = recipeDef.PotentiallyMissingIngredients(null, pawn.MapHeld);
                if (enumerable.Any() && recipeDef.dontShowIfAnyIngredientMissing
                 || enumerable.Any((ThingDef x) => x.isTechHediff)
                 || enumerable.Any((ThingDef x) => x.IsDrug) 
                 ) 
                 continue;

                if (recipeDef.targetsBodyPart)
                    foreach (var bodyPart in recipeDef.Worker.GetPartsToApplyOn(pawn, recipeDef))
                    {
                        if (recipeDef.AvailableOnNow(pawn, bodyPart))
                            cachedBodyParts.Add(bodyPart);
                        if (recipeDef.removesHediff != null)
                            cachedHediffs.Add(recipeDef.removesHediff);
                    }
                //
                if (!pawn.health.hediffSet.HasHediff(recipeDef.addsHediff, false))
                {
                    cachedBodyParts.Add(null);
                }
            }
        }

        private static readonly MethodInfo fGenerateSurgeryOption = AccessTools.Method(typeof(HealthCardUtility), "GenerateSurgeryOption");
        private static FloatMenuOption GenerateSurgeryOption(Pawn pawn, Thing thingForMedBills, RecipeDef recipe, IEnumerable<ThingDef> missingIngredients, AcceptanceReport report, int index, BodyPartRecord part = null)
        {
            return fGenerateSurgeryOption.Invoke(null, new object[] { pawn, thingForMedBills, recipe, missingIngredients, report, index, part }) as FloatMenuOption;
        }
        public static List<FloatMenuOption> GetOptions(Pawn pawn, BodyPartRecord bodyPart, Hediff hediff)
        {
            List<FloatMenuOption> list = new List<FloatMenuOption>();
            int num = 0;
            foreach (RecipeDef recipeDef in cachedSelThing.def.AllRecipes)
            {
                if (recipeDef.AvailableNow)
                {
                    AcceptanceReport report = recipeDef.Worker.AvailableReport(pawn, null);
                    if (report.Accepted || !report.Reason.NullOrEmpty())
                    {
                        IEnumerable<ThingDef> enumerable = recipeDef.PotentiallyMissingIngredients(null, cachedSelThing.MapHeld);
                        if (!enumerable.Any((ThingDef x) => x.isTechHediff))
                        {
                            if (!enumerable.Any((ThingDef x) => x.IsDrug) && (!enumerable.Any<ThingDef>() || !recipeDef.dontShowIfAnyIngredientMissing))
                            {
                                if (recipeDef.targetsBodyPart)
                                {
                                    if (bodyPart == null) continue;
                                    using (IEnumerator<BodyPartRecord> enumerator2 = recipeDef.Worker.GetPartsToApplyOn(pawn, recipeDef).GetEnumerator())
                                    {
                                        while (enumerator2.MoveNext())
                                        {
                                            BodyPartRecord part = enumerator2.Current;
                                            if (part != bodyPart) continue;
                                            //
                                            if (recipeDef.AvailableOnNow(pawn, part) && (recipeDef.removesHediff == null || recipeDef.removesHediff == hediff?.def))
                                            {
                                                list.Add(GenerateSurgeryOption(pawn, cachedSelThing, recipeDef, enumerable, report, num, part));
                                                num++;
                                            }
                                        }
                                        continue;
                                    }
                                }
                                if (!pawn.health.hediffSet.HasHediff(recipeDef.addsHediff, false))
                                {
                                    if (bodyPart != null) continue;
                                    list.Add(GenerateSurgeryOption(pawn, cachedSelThing, recipeDef, enumerable, report, num));
                                    num++;
                                }
                            }
                        }
                    }
                }
            }
            return list;
        }
    }


    [StaticConstructorOnStartup]
    public class SurgeryContextMenus : Mod
    {
        public SurgeryContextMenus(ModContentPack content) : base(content)
        {
            var harmony = new Harmony("net.avilmask.rimworld.mod.SurgeryContextMenus");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }


    }
}
