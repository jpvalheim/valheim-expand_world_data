using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ExpandWorldData.Locations;

[HarmonyPatch]
internal static class LoadingProgress
{
  private const float LocationSelection = 0.8f;
  private static LoadingIndicator? Indicator;
  private static HashSet<Vector2s>? Pending;
  private static int Total;
  private static float? Fill;

  [HarmonyPostfix, HarmonyPatch(typeof(Hud), nameof(Hud.UpdateBlackScreen))]
  private static void Update(Hud __instance)
  {
    var game = Game.instance;
    if (!__instance.m_loadingProgress.activeInHierarchy || !game || game.IsShuttingDown())
    {
      Fill = null;
      Pending = null;
      return;
    }
    if (!game.m_firstSpawn || !game.WaitingForRespawn() || !Helper.IsServer()) return;

    if (Indicator != __instance.m_loadingIndicator)
    {
      Fill = null;
      Pending = null;
    }

    var zones = ZoneSystem.instance;
    if (!zones.LocationsGenerated)
      Fill = LocationSelection * Mathf.Clamp01(zones.GenerateLocationsProgress);
    else if (InitialSpawnWait.Pregenerating)
    {
      if (Pending == null)
      {
        Pending = zones.m_locationInstances.Where(zone => !zones.IsZoneGenerated(zone.Key)
          && LocationExtra.TryGet(zone.Value.m_location, out var extra) && extra.Data.pregenerate)
          .Select(zone => zone.Key).ToHashSet();
        Total = Pending.Count;
      }
      Fill = Total == 0 ? LocationSelection : Mathf.Lerp(LocationSelection, 0.95f, 1f - (float)Pending.Count / Total);
    }
    else if (Fill.HasValue)
    {
      Fill = Mathf.Max(Fill.Value, LocationSelection);
      Pending = null;
    }
    if (Fill.HasValue) Indicator = __instance.m_loadingIndicator;
  }

  [HarmonyPostfix, HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.SetZoneGenerated), typeof(Vector2s))]
  private static void ZoneGenerated(Vector2s __0) => Pending?.Remove(__0);

  [HarmonyPostfix, HarmonyPatch(typeof(LoadingIndicator), nameof(LoadingIndicator.LateUpdate))]
  private static void Draw(LoadingIndicator __instance, bool ___m_show, Image ___m_progressIndicator, Image ___m_background,
    Color ___m_progressIndicatorOriginalColor, Color ___m_backgroundOriginalColor, VisibilityFader ___m_progressVisibility)
  {
    if (Indicator != __instance) return;
    var game = Game.instance;
    var firstSpawn = game && game.m_firstSpawn;
    var show = Fill.HasValue && ___m_show && game && !game.IsShuttingDown() && (firstSpawn || !game.WaitingForRespawn());
    if (show) ___m_progressIndicator.fillAmount = firstSpawn ? Fill.GetValueOrDefault() : 1f;
    else Indicator = null;
    ___m_progressIndicator.color = show ? ___m_progressIndicatorOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_progressIndicatorOriginalColor);
    ___m_background.color = show ? ___m_backgroundOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_backgroundOriginalColor);
  }
}
