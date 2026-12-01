extends Node3D

signal finished

@export var loop_preview: bool = false
@export var autoplay: bool = true
@export_range(0.0, 10.0, 0.1) var replay_delay: float = 1.5

@onready var animation: AnimationPlayer = $AnimationPlayer

func _ready() -> void:
	_set_world_layers(self)
	animation.animation_finished.connect(_on_animation_finished)
	if autoplay:
		play()

func _set_world_layers(node: Node) -> void:
	if node is GeometryInstance3D:
		node.layers = 4
	for child in node.get_children(true):
		_set_world_layers(child)

func play() -> void:
	animation.stop()
	$Body/Flames.prepare_death()
	animation.speed_scale = 0.55 if loop_preview else 1.0
	animation.play(&"death")
	animation.advance(0.0)

func play_death() -> void:
	play()
	animation.seek(2.05, true)
	_burst()

func _burst() -> void:
	$Blast.trigger()
	$GroundBlast.trigger()
	$Body/Flames.extinguish()

func _on_animation_finished(animation_name: StringName) -> void:
	if animation_name != &"death":
		return
	finished.emit()
	if loop_preview:
		await get_tree().create_timer(replay_delay).timeout
		play()
