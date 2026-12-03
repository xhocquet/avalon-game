using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.ECS;

namespace Meesles.Avalon.Client;

public static class PlayerStateVisibility {
  public static bool CanReadLive(Frame frame, int localPlayerId, EntityRef hero, bool onScreen) {
    if (frame == null || !hero.IsValid || !frame.Entities.IsAlive(hero) || !frame.Has<Hero>(hero)) return false;
    if (frame.GetReadOnly<Hero>(hero).PlayerId == localPlayerId) return true;
    if (!UnitLookup.TryGetPlayerTeamId(ref frame, localPlayerId, out var teamId) || teamId <= 0) return false;
    if (frame.Has<Team>(hero) && frame.GetReadOnly<Team>(hero).TeamId == teamId) return true;
    return onScreen && Visibility.IsUnitVisible(ref frame, teamId, hero);
  }
}
