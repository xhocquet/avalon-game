using xpTURN.Klotho.Core;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.Serialization;

namespace Meesles.Avalon.Sim;

[KlothoSerializable(SimulationEventTypeIds.PickupCollected)]
public partial class PickupCollectedEvent : SimulationEvent {
  public override EventMode Mode => EventMode.Synced;
  [KlothoOrder(0)] public FPVector3 Position;
  [KlothoOrder(1)] public int TypeAssetId;
}
