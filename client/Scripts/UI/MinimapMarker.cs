using Godot;

namespace Meesles.Avalon.Client;

[Tool]
[GlobalClass]
public partial class MinimapMarker : Node3D {
  public const string GroupName = "minimap_markers";

  [Export] public MinimapIconData Icon { get; set; }
  [Export] public Color Tint { get; set; } = Colors.White;

  public Vector2 WorldSize {
    get {
      var size = Icon.WorldSize;
      if (!Icon.ScaleWithOwner) return size;
      var scale = GlobalBasis.Scale.Abs();
      return size * new Vector2(scale.X, scale.Y);
    }
  }

  public override void _EnterTree() => AddToGroup(GroupName);
}
