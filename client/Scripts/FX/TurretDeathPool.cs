using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Meesles.Avalon.Client.Scripts.Entities;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.ECS;

namespace Meesles.Avalon.Client.Scripts.View;

public sealed class TurretDeathPool : IDisposable {
  public const string ScenePath = "res://Scenes/FX/TurretDeath.tscn";
  public const string FireScenePath = "res://Scenes/FX/TurretDamageFire.tscn";
  private readonly Node3D _root = new() { Name = "TurretDeaths" };
  private readonly Stack<Node3D> _idle = new();
  private readonly List<Transform3D> _transforms = new();

  public static async Task WarmupAsync(Node owner) {
    if (DisplayServer.GetName() == "headless") return;
    var sourceViewport = owner.GetViewport();
    var viewport = new SubViewport {
      Name = "TurretEffectsWarmup",
      Size = new Vector2I(256, 256),
      OwnWorld3D = true,
      Msaa3D = sourceViewport.Msaa3D,
      RenderTargetUpdateMode = SubViewport.UpdateMode.Always
    };
    owner.AddChild(viewport);
    try {
      var camera = new Camera3D { Position = new Vector3(0, 5, 12), Current = true };
      viewport.AddChild(camera);
      camera.LookAt(new Vector3(0, 2, 0));
      var fire = GD.Load<PackedScene>(FireScenePath).Instantiate<Node3D>();
      viewport.AddChild(fire);
      var death = GD.Load<PackedScene>(ScenePath).Instantiate<Node3D>();
      death.Set("autoplay", false);
      viewport.AddChild(death);
      fire.Call("set_damage_stage", 2);
      death.Call("play_death");
      for (var i = 0; i < 4; i++) {
        await owner.ToSignal(owner.GetTree(), SceneTree.SignalName.ProcessFrame);
        await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
      }
    }
    finally {
      viewport.Free();
    }
  }

  public TurretDeathPool(Node owner, Frame frame) {
    CollectTurrets(owner);
    if (frame != null && frame.AssetRegistry.TryGet<MapLayoutAsset>(out var layout)) {
      for (var i = 0; i < layout.MarkerCount; i++) {
        if (layout.MarkerTypes[i] != (int)MapMarkerType.Turret) continue;
        var position = layout.MarkerPositions[i].ToVector3();
        if (FindTransform(position) == null)
          _transforms.Add(new Transform3D(Basis.Identity, position));
      }
    }
    owner.AddChild(_root);
    using var timing = LoadingScreen.MeasurePool("Turret deaths", ScenePath, _transforms.Count);
    var scene = GD.Load<PackedScene>(ScenePath);
    foreach (var transform in _transforms) {
      var effect = scene.Instantiate<Node3D>();
      effect.Set("autoplay", false);
      _root.AddChild(effect);
      effect.Connect("finished", Callable.From(() => Return(effect)));
      Return(effect);
    }
  }

  private void CollectTurrets(Node node) {
    if (node is TurretEntity turret) _transforms.Add(turret.GlobalTransform);
    foreach (var child in node.GetChildren()) CollectTurrets(child);
  }

  private Transform3D? FindTransform(Vector3 position) {
    foreach (var transform in _transforms)
      if (transform.Origin.DistanceSquaredTo(position) < 0.25f) return transform;
    return null;
  }

  public void Play(Vector3 position) {
    if (!_idle.TryPop(out var effect)) {
      GD.PushWarning("Turret death pool exhausted.");
      return;
    }
    effect.GlobalTransform = FindTransform(position) ?? new Transform3D(Basis.Identity, position);
    effect.ProcessMode = Node.ProcessModeEnum.Inherit;
    effect.Show();
    effect.Call("play_death");
  }

  private void Return(Node3D effect) {
    effect.Hide();
    effect.ProcessMode = Node.ProcessModeEnum.Disabled;
    _idle.Push(effect);
  }

  public void Dispose() {
    if (GodotObject.IsInstanceValid(_root)) _root.QueueFree();
    _idle.Clear();
    _transforms.Clear();
  }
}
