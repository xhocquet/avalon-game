using System;
using System.Collections.Generic;
using Godot;
using Meesles.Avalon.Sim;
using xpTURN.Klotho.Core;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public abstract class CharacterEffects {
  private readonly List<IDisposable> _pools = new();
  private IDisposable _castSub;
  protected IKlothoEngine _engine;
  protected Node3D _layer;
  protected EntityViewUpdaterNode _view;

  public void Attach(SimEventHub events, Node3D layer, IKlothoEngine engine, EntityViewUpdaterNode view) {
    Detach();
    _layer = layer;
    _engine = engine;
    _view = view;
    Setup();
    _castSub = events.OnConfirmed<SkillCastEvent>(HandleCast);
  }

  public void Detach() {
    _castSub?.Dispose();
    _castSub = null;
    foreach (var pool in _pools) pool.Dispose();
    _pools.Clear();
    _engine = null;
    _layer = null;
    _view = null;
  }

  protected abstract void Setup();
  protected abstract void HandleCast(SkillCastEvent evt);

  protected EffectPool<SprintSkillEffect> CreateSprintPool(string path) =>
    CreatePool<SprintSkillEffect>(path, (effect, finished) => effect.Finished = finished, effect => effect.ResetVisual());

  protected EffectPool<HealingSkillEffect> CreateHealingPool(string path) =>
    CreatePool<HealingSkillEffect>(path, (effect, finished) => effect.Finished = finished, effect => effect.ResetVisual());

  protected EffectPool<SheenSkillEffect> CreateSheenPool(string path) =>
    CreatePool<SheenSkillEffect>(path, (effect, finished) => effect.Finished = finished, effect => effect.ResetVisual());

  protected EffectPool<HitSparkSkillEffect> CreateHitSparkPool(string path) =>
    CreatePool<HitSparkSkillEffect>(path, (effect, finished) => effect.Finished = finished, effect => effect.ResetVisual());

  private EffectPool<T> CreatePool<T>(string path, Action<T, Action<T>> bindFinished, Action<T> reset) where T : Node3D {
    var pool = new EffectPool<T>(_layer, GD.Load<PackedScene>(path), bindFinished, reset);
    _pools.Add(pool);
    return pool;
  }

  protected sealed class EffectPool<T> : IDisposable where T : Node3D {
    private readonly Node3D _layer;
    private readonly PackedScene _scene;
    private readonly Action<T, Action<T>> _bindFinished;
    private readonly Action<T> _reset;
    private readonly HashSet<T> _active = new();
    private readonly Stack<T> _idle = new();

    public EffectPool(Node3D layer, PackedScene scene, Action<T, Action<T>> bindFinished, Action<T> reset) {
      _layer = layer;
      _scene = scene;
      _bindFinished = bindFinished;
      _reset = reset;
      _idle.Push(Create());
    }

    public T Rent() {
      var effect = _idle.Count > 0 ? _idle.Pop() : Create();
      _active.Add(effect);
      return effect;
    }

    public void Dispose() {
      foreach (var effect in _active) Destroy(effect);
      _active.Clear();
      while (_idle.Count > 0) Destroy(_idle.Pop());
    }

    private T Create() {
      var effect = _scene.Instantiate<T>();
      _bindFinished(effect, Release);
      _layer.AddChild(effect);
      return effect;
    }

    private void Release(T effect) {
      if (_active.Remove(effect)) _idle.Push(effect);
    }

    private void Destroy(T effect) {
      if (!GodotObject.IsInstanceValid(effect)) return;
      _bindFinished(effect, null);
      _reset(effect);
      effect.QueueFree();
    }
  }
}
