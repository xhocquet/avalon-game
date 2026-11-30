using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Meesles.Avalon.Client.Scripts.Entities;

public partial class HoverOutlineRenderer : Node {
  internal const string EffectPath = "res://Assets/FX/StencilOutline/HoverStencilOutline.tres";
  internal static readonly string[] PreloadPaths = {
    "res://Assets/FX/StencilOutline/shaders/stencil_copy.glsl",
    "res://Assets/FX/StencilOutline/shaders/jump_flood.glsl",
    "res://Assets/FX/StencilOutline/shaders/draw_outline.glsl",
    "res://Assets/UI/TeamPalette.tres",
    EffectPath
  };

  public bool IsPrewarmed { get; private set; }
  public int MaterialVariantCount => _materials.Count;
  private Task _prewarmTask;

  public static HoverOutlineRenderer ForCamera(Camera3D camera) {
    var renderer = camera.GetNodeOrNull<HoverOutlineRenderer>("HoverOutlineRenderer");
    if (renderer != null) return renderer;
    renderer = new HoverOutlineRenderer { Name = "HoverOutlineRenderer" };
    camera.AddChild(renderer);
    return renderer;
  }

  public Task PrewarmAsync(IReadOnlyList<PackedScene> scenes, Action<double> progress = null,
    Action<int, int> detail = null) {
    return _prewarmTask ??= PrewarmScenes(scenes, progress, detail);
  }

  private async Task PrewarmScenes(IReadOnlyList<PackedScene> scenes, Action<double> progress,
    Action<int, int> detail) {
    if (_effect == null || DisplayServer.GetName() == "headless") return;
    var holder = new Node3D {
      Name = "OutlinePrewarm",
      Position = new Vector3(0, -0.05f, -Mathf.Max(2f, _camera.Near + 1f)),
      Scale = Vector3.One * 0.02f,
      ProcessMode = ProcessModeEnum.Disabled
    };
    _camera.AddChild(holder);
    var previews = new List<(Node3D Node, List<MeshInstance3D> Meshes)>();
    try {
      detail?.Invoke(0, 0);
      var columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(scenes.Count)));
      var rows = (scenes.Count + columns - 1) / columns;
      for (var i = 0; i < scenes.Count; i++) {
        var preview = scenes[i].Instantiate<Node3D>();
        holder.AddChild(preview);
        var meshes = new List<MeshInstance3D>();
        previews.Add((preview, meshes));
        HoverOutline.CollectMeshes(preview, meshes);
        PlacePrewarmPreview(holder, preview, meshes,
          new Vector3((i % columns - (columns - 1) * 0.5f) * 8f,
            (i / columns - (rows - 1) * 0.5f) * 8f, 0));
      }
      await DrawPrewarmFrame();
      for (var team = 0; team < 3; team++) {
        for (var state = 1; state <= 3; state++) {
          detail?.Invoke(team, state);
          foreach (var preview in previews)
            SetTarget(preview.Node, preview.Meshes, team, (state & 1) != 0, (state & 2) != 0);
          await DrawPrewarmFrame();
          await DrawPrewarmFrame();
          progress?.Invoke((team * 3 + state) / 9.0);
        }
      }
      IsPrewarmed = true;
    }
    finally {
      foreach (var preview in previews) HideTarget(preview.Node);
      holder.Free();
    }
  }

  private static void PlacePrewarmPreview(Node3D holder, Node3D preview,
    IReadOnlyList<MeshInstance3D> meshes, Vector3 position) {
    preview.Position = Vector3.Zero;
    var bounds = new Aabb();
    var hasBounds = false;
    var inverse = holder.GlobalTransform.AffineInverse();
    foreach (var mesh in meshes) {
      if (mesh.Mesh == null) continue;
      var localBounds = (inverse * mesh.GlobalTransform) * mesh.GetAabb();
      bounds = hasBounds ? bounds.Merge(localBounds) : localBounds;
      hasBounds = true;
    }
    var size = Mathf.Max(bounds.Size.X, Mathf.Max(bounds.Size.Y, bounds.Size.Z));
    var scale = size > 0 ? 6f / size : 1f;
    preview.Scale *= scale;
    preview.Position = position - bounds.GetCenter() * scale;
  }

  private async Task DrawPrewarmFrame() {
    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
  }
  private sealed class Target {
    public bool Selected;
    public bool Hovered;
    public readonly List<(MeshInstance3D Mesh, int Surface, Material Original)> Overrides = new();
  }

  private readonly Dictionary<(Material Material, int Reference), BaseMaterial3D> _materials = new();
  private readonly HashSet<Material> _unsupportedMaterials = new();
  private readonly Dictionary<Node3D, Target> _targets = new();
  private readonly List<Node3D> _expired = new();
  private Camera3D _camera;
  private Compositor _compositor;
  private Compositor _activeCompositor;
  private CompositorEffect _effect;

  public override void _Ready() {
    _camera = GetParent<Camera3D>();
    if (RenderingServer.GetCurrentRenderingMethod() != "forward_plus" || GetViewport().Msaa3D != Viewport.Msaa.Disabled) {
      GD.PushWarning("Unit outlines require Forward+ with MSAA disabled.");
      SetProcess(false);
      return;
    }
    _effect = (CompositorEffect)GD.Load<CompositorEffect>(EffectPath).Duplicate();
    _effect.Enabled = false;
    _effect.Set("team_colors", new Godot.Collections.Array<Color> {
      TeamPalette.Default.ForTeam(-1), TeamPalette.Default.ForTeam(1), TeamPalette.Default.ForTeam(2)
    });
    _compositor = _camera.Compositor;
    _activeCompositor = new Compositor();
    var effects = _compositor == null ? new Godot.Collections.Array<CompositorEffect>()
      : new Godot.Collections.Array<CompositorEffect>(_compositor.CompositorEffects);
    effects.Add(_effect);
    _activeCompositor.CompositorEffects = effects;
    _camera.Compositor = _activeCompositor;
    SetProcess(false);
  }

  public void SetTarget(Node3D target, IReadOnlyList<MeshInstance3D> meshes, int teamId, bool selected, bool hovered) {
    if (_effect == null) return;
    if (_targets.Remove(target, out var previous)) Restore(previous);
    if (selected || hovered) {
      var state = new Target { Selected = selected, Hovered = hovered };
      var team = teamId is 1 or 2 ? teamId : 0;
      var reference = team | (selected ? 4 : 0) | (hovered ? 8 : 0);
      foreach (var mesh in meshes) {
        if (!GodotObject.IsInstanceValid(mesh) || mesh.Mesh == null) continue;
        if (mesh.MaterialOverride != null) {
          var original = mesh.MaterialOverride;
          if (StencilMaterial(original, reference, mesh, -1) is not { } stencil) continue;
          state.Overrides.Add((mesh, -1, original));
          mesh.MaterialOverride = stencil;
        }
        else {
          for (var surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++) {
            var original = mesh.GetSurfaceOverrideMaterial(surface);
            if (StencilMaterial(mesh.GetActiveMaterial(surface), reference, mesh, surface) is not { } stencil) continue;
            state.Overrides.Add((mesh, surface, original));
            mesh.SetSurfaceOverrideMaterial(surface, stencil);
          }
        }
      }
      _targets.Add(target, state);
    }
    UpdateLayers();
  }

  private BaseMaterial3D StencilMaterial(Material original, int reference, MeshInstance3D mesh, int surface) {
    if (original is not BaseMaterial3D material) {
      if (_unsupportedMaterials.Add(original))
        GD.PushWarning($"Stencil outline does not support {original?.GetClass() ?? "default material"} on {mesh.GetPath()} (surface {surface}).");
      return null;
    }
    var key = (original, reference);
    if (_materials.TryGetValue(key, out var cached)) return cached;
    var stencil = (BaseMaterial3D)material.Duplicate();
    stencil.StencilMode = BaseMaterial3D.StencilModeEnum.Custom;
    stencil.StencilFlags = (int)BaseMaterial3D.StencilFlagsEnum.Write;
    stencil.StencilReference = reference;
    _materials.Add(key, stencil);
    return stencil;
  }

  private static void Restore(Target target) {
    foreach (var (mesh, surface, original) in target.Overrides) {
      if (!GodotObject.IsInstanceValid(mesh)) continue;
      if (surface < 0) mesh.MaterialOverride = original;
      else mesh.SetSurfaceOverrideMaterial(surface, original);
    }
  }

  private void UpdateLayers() {
    var selected = false;
    var hovered = false;
    foreach (var target in _targets.Values) {
      if (target.Overrides.Count == 0) continue;
      selected |= target.Selected;
      hovered |= target.Hovered;
    }
    _effect.Set("selection_active", selected);
    _effect.Set("hover_active", hovered);
    _effect.Enabled = selected || hovered;
    SetProcess(_targets.Count > 0);
  }

  public void HideTarget(Node3D target) {
    if (target == null) return;
    if (_targets.Remove(target, out var state)) Restore(state);
    if (_effect != null) UpdateLayers();
  }

  public override void _Process(double delta) {
    _expired.Clear();
    foreach (var target in _targets.Keys)
      if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree() || !target.IsVisibleInTree()) _expired.Add(target);
    foreach (var target in _expired) HideTarget(target);
  }

  public override void _ExitTree() {
    foreach (var state in _targets.Values) Restore(state);
    _targets.Clear();
    if (_activeCompositor != null && GodotObject.IsInstanceValid(_camera) && _camera.Compositor == _activeCompositor)
      _camera.Compositor = _compositor;
    if (_activeCompositor != null) {
      _activeCompositor.CompositorEffects = new Godot.Collections.Array<CompositorEffect>();
      _activeCompositor.Dispose();
      _activeCompositor = null;
    }
    if (_effect != null) {
      _effect.Enabled = false;
      _effect.Call("release_resources");
      _effect.Dispose();
      _effect = null;
    }
    _materials.Clear();
    _unsupportedMaterials.Clear();
  }
}
