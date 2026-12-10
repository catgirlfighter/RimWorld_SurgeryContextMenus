using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace SurgeryContextMenus.Patches
{
    [HarmonyPatch(typeof(ITab_Pawn_Health), "FillTab")]
    static class ITab_Pawn_Health_FillTab_SurgeryContextMenus
    {
        private static PropertyInfo FSelThing;
        internal static bool Prepare()
        {
            FSelThing = AccessTools.Property(typeof(ITab_Pawn_Health), "SelThing");
            if (FSelThing == null) Log.Message("[SurgeryContextMenus] Couldn't find property ITab_Pawn_Health_FillTab.SelThing");
            return FSelThing != null;
        }

        internal static void Prefix(ITab_Pawn_Health __instance)
        {
            SurgeryContextMenusUtility.CachePawn(FSelThing.GetValue(__instance) as Thing);
        }
    }
}
