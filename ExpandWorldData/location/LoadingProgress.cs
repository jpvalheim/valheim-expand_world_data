using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ExpandWorldData.Locations;

[HarmonyPatch]
internal static class LoadingProgress
{
  private static (LoadingIndicator? Bar, HashSet<Vector2s>? Pending, int Total, float? DelayStart) Load;
  private static LoadingIndicator? Drawn;

  [HarmonyPostfix, HarmonyPatch(typeof(Hud), nameof(Hud.UpdateBlackScreen))]
  private static void Update(Hud __instance)
  {
    var bar = __instance.m_loadingIndicator;
    var game = Game.instance;
    var visible = __instance.m_loadingProgress.activeInHierarchy && game && !game.IsShuttingDown();
    if (!visible || Load.Bar != bar) Load = default;
    if (!visible || !game || !game.m_firstSpawn || !game.WaitingForRespawn() || !Helper.IsServer()) return;

    var zones = ZoneSystem.instance;
    if (!Load.DelayStart.HasValue && InitialSpawnWait.DelayProgress.HasValue)
      Load.DelayStart = Load.Bar == bar ? Progress() : 0f;
    if (!zones.LocationsGenerated || InitialSpawnWait.Pregenerating || Load.DelayStart.HasValue) Load.Bar = bar;
    if (!InitialSpawnWait.Pregenerating || Load.Pending != null) return;
    Load.Pending = zones.m_locationInstances.Where(zone => !zones.IsZoneGenerated(zone.Key)
      && LocationExtra.TryGet(zone.Value.m_location, out var extra) && extra.Data.pregenerate)
      .Select(zone => zone.Key).ToHashSet();
    Load.Total = Load.Pending.Count;
  }

  [HarmonyPostfix, HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.SetZoneGenerated), typeof(Vector2s))]
  private static void ZoneGenerated(Vector2s __0)
  {
    if (InitialSpawnWait.Pregenerating) Load.Pending?.Remove(__0);
  }

  private static float Progress()
  {
    if (Load.DelayStart is float start && InitialSpawnWait.DelayProgress is float delay)
      return Mathf.Lerp(start, 0.99f, delay);
    var zones = ZoneSystem.instance;
    if (zones && !zones.LocationsGenerated) return 0.8f * Mathf.Clamp01(zones.GenerateLocationsProgress);
    return Load.Pending is { } pending && Load.Total > 0 ? Mathf.Lerp(0.8f, 0.95f, 1f - (float)pending.Count / Load.Total) : 0.8f;
  }

  [HarmonyPostfix, HarmonyPatch(typeof(LoadingIndicator), nameof(LoadingIndicator.LateUpdate))]
  private static void Draw(LoadingIndicator __instance, bool ___m_show, Image ___m_progressIndicator, Image ___m_background,
    Color ___m_progressIndicatorOriginalColor, Color ___m_backgroundOriginalColor, VisibilityFader ___m_progressVisibility)
  {
    if (Load.Bar != __instance && Drawn != __instance) return;
    var game = Game.instance;
    var firstSpawn = game && game.m_firstSpawn;
    var show = Load.Bar == __instance && ___m_show && game && !game.IsShuttingDown() && (firstSpawn || !game.WaitingForRespawn());
    if (show) ___m_progressIndicator.fillAmount = firstSpawn ? Progress() : 1f;
    else if (Load.Bar == __instance) Load = default;
    Drawn = show ? __instance : null;
    ___m_progressIndicator.color = show ? ___m_progressIndicatorOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_progressIndicatorOriginalColor);
    ___m_background.color = show ? ___m_backgroundOriginalColor : ___m_progressVisibility.ModifyColorVisibility(___m_backgroundOriginalColor);
  }
}
