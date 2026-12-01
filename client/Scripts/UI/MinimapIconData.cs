using Godot;

namespace Meesles.Avalon.Client;

[Tool]
[GlobalClass]
public partial class MinimapIconData : Resource {
  public enum IconStyle { Icon, Portrait, Dot }

  [Export] public IconStyle Style { get; set; }
  [Export] public Texture2D Texture { get; set; }
  [Export] public Vector2 WorldSize { get; set; } = new(10, 10);
  [Export] public bool ScaleWithOwner { get; set; } = true;
}
