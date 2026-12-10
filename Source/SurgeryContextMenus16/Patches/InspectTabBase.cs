using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SurgeryContextMenus.Patches
{
    [HarmonyPatch(typeof(InspectTabBase), "OnOpen")]
    static class ITab_CloseTab_SurgeryContextMenusPatch
    {
        internal static void Postfix(ITab __instance)
        {
            //hamhanded but what can you do?
            if (!(__instance is ITab_Pawn_Health)) return;
            SurgeryContextMenusUtility.CachePawn(null);
        }
    }
}
