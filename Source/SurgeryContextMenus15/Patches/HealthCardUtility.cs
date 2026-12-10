using System;
using System.Collections;
using System.Collections.Generic;
using System.Deployment.Internal;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace SurgeryContextMenus.Patches
{
    //private static IEnumerable<IGrouping<BodyPartRecord, Hediff>> VisibleHediffGroupsInOrder(Pawn pawn, bool showBloodLoss)
    [HarmonyPatch(typeof(HealthCardUtility), "VisibleHediffGroupsInOrder")]
    static class HealthCardUtility_VisibleHediffs_SurgeryContextMenusPatch
    {
        private static IEnumerable<IGrouping<BodyPartRecord, Hediff>> SurgeryVisibleHediffGroupsInOrder(Pawn pawn, bool showBloodLoss)
        {

            List<Hediff_MissingPart> mpca = pawn.health.hediffSet.GetMissingPartsCommonAncestors();
            HashSet<BodyPartRecord> usedBodyParts = new HashSet<BodyPartRecord>();
            foreach (IGrouping<BodyPartRecord, Hediff> grouping in from x in mpca group x by x.Part into x select x)
            {
                usedBodyParts.Add(grouping.Key);
                yield return grouping;
            }

            IEnumerable<Hediff> list = from d in pawn.health.hediffSet.hediffs
                                       where d.Visible 
                                        && (showBloodLoss || d.def != HediffDefOf.BloodLoss)
                                        && !(d is Hediff_MissingPart)
                                        && (d.def.isBad 
                                            || (d is Hediff_AddedPart)
                                            || SurgeryContextMenusUtility.cachedHediffs.Contains(d.def))
                                       select d;
            //
            foreach (IGrouping<BodyPartRecord, Hediff> grouping in from x in list group x by x.Part into x select x)
            {
                yield return grouping;
                usedBodyParts.Add(grouping.Key);
            }

            foreach (IGrouping<BodyPartRecord, Hediff> grouping in
                from part in SurgeryContextMenusUtility.cachedBodyParts.Where(item => !usedBodyParts.Contains(item))
                group null as Hediff by part into x
                select x)
            {
                yield return grouping;
            }
            mpca = null;
            yield break;
        }

        internal static bool Prefix(Pawn pawn, bool showBloodLoss, ref IEnumerable<IGrouping<BodyPartRecord, Hediff>> __result)
        {
            if (!SurgeryContextMenusUtility.SurgeryMode || !SurgeryContextMenusUtility.cachedShouldAllowOperations) return true;

            __result = SurgeryVisibleHediffGroupsInOrder(pawn, showBloodLoss);
            __result = __result.OrderByDescending(x => x.Key == null ? 9999999f : (int)x.Key.height * 10000 + x.Key.coverageAbsWithChildren);
            return false;
        }
    }


    [HarmonyPatch(typeof(HealthCardUtility), "DrawHediffRow")]
    static class HealthCardUtility_DrawHediffRow_SurgeryContextMenusPatch
    {
        private static MethodInfo fDoRightRowHighlight;
        private static MethodInfo fGetTooltip;
        internal static bool Prepare()
        {
            fDoRightRowHighlight = AccessTools.Method(typeof(HealthCardUtility), "DoRightRowHighlight");
            if (fDoRightRowHighlight == null) Log.Message("[SurgeryContextMenus] Couldn't find method HealthCardUtility.DoRightRowHighlight");
            fGetTooltip = AccessTools.Method(typeof(HealthCardUtility), "GetTooltip");
            if (fGetTooltip == null) Log.Message("[SurgeryContextMenus] Couldn't find method HealthCardUtility.GetTooltip");
            return fDoRightRowHighlight != null && fGetTooltip != null;
        }

        private static IEnumerable<IGrouping<int, Hediff>> GroupHediffs(IEnumerable<Hediff> hediffs)
        {
            foreach (IGrouping<int, Hediff> source in from x in hediffs  group x by x == null ? 0 : x.UIGroupKey)
            {
                yield return source;
            }
            yield break;
        }

        internal static bool Prefix(Rect rect, Pawn pawn, IEnumerable<Hediff> diffs, ref float curY, float rowLeftPad = 0f)
        {
            if (!(diffs is IGrouping<BodyPartRecord, Hediff> diffGrouping)) return true;

            //surgical mode
            if (SurgeryContextMenusUtility.SurgeryMode)
            {
                var num = rect.width * 0.375f;
                var width = rect.width - num;
                var height = 22f;
                var part = diffGrouping.Key;
                string leftText;
                Color leftColor;
                if (part == null)
                {
                    leftColor = HealthUtility.RedColor;
                    leftText = "WholeBody".Translate();
                }
                else
                {
                    leftColor = HealthUtility.GetPartConditionLabel(pawn, part).Second;
                    leftText = part.LabelCap;
                }

                var groupings = GroupHediffs(diffs);
                var a = height;
                var b = height * groupings.Count();

                fDoRightRowHighlight.Invoke(null, new object[] { new Rect(0f, curY, rect.width, Mathf.Max(a, b)) });
                GUI.color = leftColor;
                Widgets.Label(new Rect(rowLeftPad, curY, num, 100f), leftText);

                foreach (var grouping in groupings)
                {
                    Hediff hediff = null;
                    int cnt = 0;
                    foreach (var item in grouping)
                    {
                        if (cnt == 0)
                        {
                            hediff = item;
                        }
                        cnt++;
                    }
                    string rightText;
                    Color rightColor;
                    if (hediff == null)
                    {
                        rightColor = Color.gray;
                        rightText = "NoHealthConditions".Translate();
                    }
                    else
                    {
                        rightColor = hediff.LabelColor;
                        rightText = hediff.LabelCap;
                        if (cnt > 1) rightText = $"{rightText} x{cnt}";
                    }
                    Rect rightRect = new Rect(num, curY, width, height);
                    GUI.color = Color.white;
                    Widgets.DrawHighlightIfMouseover(rightRect);
                    GUI.color = rightColor;
                    Widgets.Label(rightRect, rightText);
                    curY += height;

                    if (Mouse.IsOver(rightRect))
                    {
                        int tipCnt = 0;
                        foreach (var item in grouping)
                        {
                            if (item != null)
                                TooltipHandler.TipRegion(rightRect, new TipSignal(() => item.GetTooltip(pawn, false), (int)curY + 7857 + tipCnt++, TooltipPriority.Default));
                        }
                        //
                        if (part != null)
                        {
                            TooltipHandler.TipRegion(rightRect, new TipSignal(() => fGetTooltip.Invoke(null, new object[] { pawn, part } ) as string, (int)curY + 7857 + tipCnt++, TooltipPriority.Pawn));
                        }
                        //
                        if (Widgets.ButtonInvisible(rightRect, true))
                        {
                            var list = SurgeryContextMenusUtility.GetOptions(pawn, part, hediff);
                            if(list.Count() > 0) Find.WindowStack.Add(new FloatMenu(list));
                        }
                    }
                }

                return false;
            }

            //plugging possible empty slots showing in non-surgical mode
            if (diffs.Any(x => x == null))
            {
                var num = rect.width * 0.375f;
                float width = rect.width - num;
                var part = diffGrouping.Key;
                string leftText;
                Color leftColor;
                string rightText = "NoHealthConditions".Translate();
                if (part == null)
                {
                    leftColor = HealthUtility.RedColor;
                    leftText = "WholeBody".Translate(); 
                }
                else
                {
                    leftColor = HealthUtility.GetPartConditionLabel(pawn, part).Second;
                    leftText = part.LabelCap;
                }
                var a = Text.CalcHeight(leftText, num);
                var b = Text.CalcHeight(rightText, num);

                fDoRightRowHighlight.Invoke(null, new object[] { new Rect(0f, curY, rect.width, Mathf.Max(a, b)) } );
                
                GUI.color = leftColor;
                Widgets.Label(new Rect(rowLeftPad, curY, num, 100f), leftText);

                GUI.color = Color.gray;
                Rect rightRect = new Rect(num, curY, width, b);
                Widgets.DrawHighlightIfMouseover(rightRect);
                Widgets.Label(rightRect, rightText);

                curY += Mathf.Max(a, b);
                return false;
            } else
                return true;
        }
    }

    [HarmonyPatch(typeof(HealthCardUtility), nameof(HealthCardUtility.DrawHediffListing))]
    static class HealthCardUtility_DrawHediffListing_SurgeryContextMenusPatch
    {
        internal static void Prefix(Rect rect)
        {
            if (!SurgeryContextMenusUtility.cachedShouldAllowOperations) return;
            //
            string tmptext = "MedicalOperationsShort".Translate();
            Vector2 tmpvector = Text.CalcSize(tmptext);
            Rect rect0 = new Rect(rect.x, rect.y - 27f, tmpvector.x + 28f, tmpvector.y);
            bool surgeryMode = SurgeryContextMenusUtility.SurgeryMode;
            Widgets.CheckboxLabeled(rect0, tmptext, ref surgeryMode);
            SurgeryContextMenusUtility.SurgeryMode = surgeryMode;
        }
    }
}
