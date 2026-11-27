using Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public partial class PickupCollectEffect : Node3D {
  public void Start(PackedScene scene, Vector3 position, Node3D source = null) {
    Node3D visual;
    if (source != null) {
      visual = (Node3D)source.Duplicate();
    }
    else {
      var template = scene.Instantiate<Node3D>();
      var animation = template.GetNode<AnimationPlayer>("AnimationPlayer");
      animation.Play(animation.Autoplay);
      animation.Advance(0);
      visual = template.GetNode<Node3D>("Spinner");
      template.RemoveChild(visual);
      template.Free();
    }

    AddChild(visual);
    GlobalPosition = position;
    foreach (var child in visual.FindChildren("*", "GPUParticles3D", true, false))
      ((GpuParticles3D)child).Emitting = false;

    var tween = CreateTween();
    tween.SetParallel();
    tween.TweenProperty(this, "scale", Vector3.One * 1.2f, 0.1).SetTrans(Tween.TransitionType.Back)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(this, "position:y", Position.Y + 0.65f, 0.34).SetTrans(Tween.TransitionType.Quad)
      .SetEase(Tween.EaseType.Out);
    tween.TweenProperty(this, "scale", Vector3.One * 0.001f, 0.24).SetDelay(0.1)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    tween.Chain().TweenCallback(Callable.From(QueueFree));
  }
}
