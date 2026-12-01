extends Node3D

var _stage: int = -1
@onready var _fires: Array[PyroluxFire3D] = [$North, $East, $South, $West, $Roof]

func _ready() -> void:
	for fire in _fires:
		for layer in fire.get_children(true):
			if layer is GeometryInstance3D:
				layer.layers = 4
	reset()

func reset() -> void:
	_stage = 0
	for fire in _fires:
		fire.stop()
	hide()
	process_mode = Node.PROCESS_MODE_DISABLED

func set_damage_stage(stage: int) -> void:
	if stage == _stage:
		return
	if stage <= 0:
		reset()
		return
	_stage = stage
	process_mode = Node.PROCESS_MODE_INHERIT
	show()
	for fire in _fires:
		var burning: bool = stage >= 2 or fire.name == &"North" or fire.name == &"South"
		fire.flame_height = (2.3 if fire.name == &"Roof" else 1.6) if stage >= 2 else 0.85
		fire.amount = 1.0 if stage >= 2 else 0.65
		if burning:
			fire.play()
		else:
			fire.stop()

func prepare_death() -> void:
	_stage = -1
	process_mode = Node.PROCESS_MODE_INHERIT
	show()
	for fire in _fires:
		fire.fade_time = 0.2
		fire.amount = 0.0
		fire.play()

func extinguish() -> void:
	for fire in _fires:
		fire.stop()
