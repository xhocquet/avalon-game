using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace Meesles.Avalon;

public partial class LoadingScreen {
  private static readonly string[] StageNames = { "Resources", "Scene setup", "Entity pools", "Outline warmup", "First frame" };
  private sealed class LoadTask {
    public int Stage;
    public string Name;
    public string Path;
    public string Detail = "queued";
    public string State = "queued";
    public double Started;
    public double Duration;
    public Label Tile;
  }

  public sealed class Measurement : IDisposable {
    private readonly LoadingScreen _screen;
    private readonly LoadTask _task;
    private bool _disposed;
    internal Measurement(LoadingScreen screen, int stage, string name, string path) {
      _screen = screen;
      _task = screen.AddTask(stage, name, path);
      screen.StartTask(_task);
    }
    public void Fail() => _task.State = "failed";
    public void Dispose() {
      if (_disposed) return;
      _disposed = true;
      _screen.FinishTask(_task, _task.State == "failed" ? "failed" : "done");
    }
  }

  public static Measurement MeasureSetup(string name, string path = "") =>
    IsInstanceValid(_active) ? new Measurement(_active, 1, name, path) : null;

  public static Measurement MeasurePool(string name, string path, int count) =>
    IsInstanceValid(_active) ? new Measurement(_active, 2, $"{name} ×{count}", path) : null;

  private readonly List<LoadTask> _tasks = new();
  private readonly StringBuilder _report = new();
  private readonly string[] _stageStates = { "queued", "queued", "queued", "queued", "queued" };
  private readonly double[] _stageDurations = new double[5];
  private readonly double[] _stageStarted = new double[5];
  private Label[] _stageRows;
  private Label _current;
  private Label _resourcePath;
  private GridContainer _grid;
  private RichTextLabel _log;
  private LoadTask _currentTask;
  private string _currentBatchName;
  private int _shownStage = -1;
  private double _started;
  private bool _failed;
  private static double Now => Time.GetTicksUsec() / 1000000.0;

  private void InitializeDiagnostics() {
    _started = Now;
    _current = GetNode<Label>("%Current");
    _resourcePath = GetNode<Label>("%ResourcePath");
    _grid = GetNode<GridContainer>("%Tasks");
    _log = GetNode<RichTextLabel>("%TimingLog");
    _stageRows = GetNode<VBoxContainer>("%Stages").GetChildren().Cast<Label>().ToArray();
    var details = GetNode<Button>("%Details");
    details.Toggled += expanded => {
      _log.Visible = expanded;
      details.Text = expanded ? "Hide timing log" : "Show timing log";
    };
  }

  public override void _Process(double delta) {
    if (_stageRows == null) return;
    _percentage.Text = $"{(int)_bar.Value}% · {Now - _started:0.0}s";
    _grid.Columns = Math.Max(1, (int)(_grid.GetParent<Control>().Size.X / 185));
    for (var stage = 0; stage < StageNames.Length; stage++) {
      var tasks = _tasks.Where(task => task.Stage == stage).ToArray();
      var done = tasks.Count(task => task.State is "done" or "skipped");
      var duration = _stageDurations[stage];
      if (_stageStates[stage] == "running") duration = Now - _stageStarted[stage];
      if (stage == 2) duration = tasks.Sum(task => task.State == "running" ? Now - task.Started : task.Duration);
      var count = tasks.Length > 0 ? $" · {done}/{tasks.Length}" : "";
      var name = stage == 1 ? "Scene setup (includes pools)" : StageNames[stage];
      _stageRows[stage].Text = $"{name} · {_stageStates[stage]}{count} · {duration:0.00}s";
      _stageRows[stage].Modulate = StatusColor(_stageStates[stage]);
    }
    if (_failed) return;
    if (_currentTask != null) {
      var elapsed = _currentTask.State == "running" ? Now - _currentTask.Started : _currentTask.Duration;
      _current.Text = $"{_currentBatchName ?? _currentTask.Name} · {_currentTask.Detail} · {elapsed:0.00}s";
      _resourcePath.Text = _currentBatchName == null ? _currentTask.Path : "All previews share each rendered warmup frame · hover tiles for resource paths";
      _resourcePath.TooltipText = _currentBatchName == null ? _currentTask.Path : "";
      UpdateTile(_currentTask);
      if (_currentBatchName != null)
        foreach (var task in _tasks.Where(task => task.Stage == 3)) UpdateTile(task);
    }
  }

  private static Color StatusColor(string status) => status switch {
    "done" => new Color(0.57f, 0.8f, 0.65f),
    "running" => new Color(1f, 0.8f, 0.46f),
    "failed" => new Color(1f, 0.45f, 0.4f),
    _ => new Color(0.65f, 0.65f, 0.65f)
  };

  private LoadTask AddTask(int stage, string name, string path = "") {
    var task = new LoadTask { Stage = stage, Name = name, Path = path };
    _tasks.Add(task);
    if (_shownStage == stage) AddTile(task);
    return task;
  }

  private void ShowStage(int stage) {
    if (_shownStage == stage) return;
    foreach (var task in _tasks) task.Tile = null;
    foreach (var child in _grid.GetChildren()) { _grid.RemoveChild(child); child.QueueFree(); }
    _shownStage = stage;
    foreach (var task in _tasks.Where(task => task.Stage == stage)) AddTile(task);
    GetNode<ScrollContainer>("%TaskScroll").ScrollVertical = 0;
  }

  private void AddTile(LoadTask task) {
    var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    var style = new StyleBoxFlat {
      BgColor = new Color(0.09f, 0.09f, 0.09f, 0.92f),
      ContentMarginLeft = 8,
      ContentMarginRight = 8,
      ContentMarginTop = 6,
      ContentMarginBottom = 6
    };
    panel.AddThemeStyleboxOverride("panel", style);
    task.Tile = new Label {
      TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
    };
    task.Tile.AddThemeFontSizeOverride("font_size", 13);
    panel.AddChild(task.Tile);
    _grid.AddChild(panel);
    UpdateTile(task);
  }

  private static void UpdateTile(LoadTask task) {
    if (task.Tile == null) return;
    var elapsed = task.State == "running" ? Now - task.Started : task.Duration;
    task.Tile.Text = $"{task.Name}\n{task.State} · {elapsed:0.00}s";
    task.Tile.Modulate = StatusColor(task.State);
    task.Tile.GetParent<Control>().TooltipText = $"{task.Path}\n{task.Detail}";
  }

  private void StartTask(LoadTask task) {
    if (_stageStates[task.Stage] != "running") _stageStarted[task.Stage] = Now;
    _stageStates[task.Stage] = "running";
    task.State = "running";
    task.Detail = "starting";
    task.Started = Now;
    _currentTask = task;
    ShowStage(task.Stage);
    Callable.From(() => {
      if (!IsInstanceValid(this) || task.Tile == null) return;
      var scroll = GetNode<ScrollContainer>("%TaskScroll");
      if (scroll.IsAncestorOf(task.Tile)) scroll.EnsureControlVisible(task.Tile);
    }).CallDeferred();
    WriteLog($"START {StageNames[task.Stage]} / {task.Name} {task.Path}");
    UpdateTile(task);
  }

  private void FinishTask(LoadTask task, string state = "done") {
    task.Duration = Now - task.Started;
    task.State = state;
    task.Detail = state;
    if (state == "failed") _stageStates[task.Stage] = "failed";
    UpdateTile(task);
    WriteLog($"{state.ToUpperInvariant()} {task.Name} {task.Duration:0.000}s");
  }

  private void FinishStage(int stage, double started, string state = "done") {
    if (_stageStates[stage] != "failed") _stageStates[stage] = state;
    _stageDurations[stage] = Now - started;
  }

  private void WriteLog(string message) {
    var line = $"[Loading +{Now - _started:0.000}s] {message}";
    _report.AppendLine(line);
    _log.AddText(line + "\n");
    GD.Print(line);
  }

  private void PrintSummary() {
    WriteLog($"COMPLETE total={Now - _started:0.000}s; scene setup includes entity pools; outline preview times overlap");
    for (var stage = 0; stage < StageNames.Length; stage++) {
      var duration = stage == 2 ? _tasks.Where(task => task.Stage == 2).Sum(task => task.Duration) : _stageDurations[stage];
      WriteLog($"STAGE {StageNames[stage]} {_stageStates[stage]} {duration:0.000}s");
    }
    foreach (var task in _tasks.OrderByDescending(task => task.Duration).Take(8))
      WriteLog($"SLOW {task.Duration:0.000}s {StageNames[task.Stage]} / {task.Name} {task.Path}");
    SaveReport();
  }

  private void SaveReport() {
    DirAccess.MakeDirRecursiveAbsolute("user://logs");
    using var report = FileAccess.Open("user://logs/loading-latest.log", FileAccess.ModeFlags.Write);
    if (report != null) report.StoreString(_report.ToString());
  }
}
