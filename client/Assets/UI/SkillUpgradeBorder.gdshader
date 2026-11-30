shader_type canvas_item;
render_mode unshaded;

uniform vec4 border_color : source_color = vec4(0.95, 0.76, 0.075, 1.0);
uniform float border_width : hint_range(0.5, 4.0) = 2.0;
uniform float dash_length : hint_range(1.0, 40.0) = 14.0;
uniform float gap_length : hint_range(1.0, 20.0) = 5.0;
uniform float speed : hint_range(0.0, 40.0) = 10.0;
uniform float glow_width : hint_range(0.5, 8.0) = 3.0;
uniform float glow_strength : hint_range(0.0, 1.0) = 0.35;

void fragment() {
	vec2 size = 1.0 / max(fwidth(UV), vec2(0.00001));
	vec2 point = UV * size;
	vec4 edges = vec4(point.y, size.x - point.x, size.y - point.y, point.x);
	float edge = min(min(edges.x, edges.y), min(edges.z, edges.w));
	float perimeter = 2.0 * (size.x + size.y);
	float along;
	if (edge == edges.x) {
		along = point.x;
	} else if (edge == edges.y) {
		along = size.x + point.y;
	} else if (edge == edges.z) {
		along = size.x + size.y + size.x - point.x;
	} else {
		along = perimeter - point.y;
	}
	float count = max(1.0, round(perimeter / (dash_length + gap_length)));
	float period = perimeter / count;
	float phase = mod(along - TIME * speed - dash_length * 0.5 + period * 0.5, period) - period * 0.5;
	float dash_distance = abs(phase) - dash_length * 0.5;
	float dash = 1.0 - smoothstep(-0.5, 0.5, dash_distance);
	float border = 1.0 - smoothstep(border_width - 0.5, border_width + 0.5, edge);
	vec2 glow_distance = max(vec2(edge - border_width, dash_distance), vec2(0.0));
	float glow = glow_strength * exp(-3.0 * dot(glow_distance, glow_distance) / (glow_width * glow_width));
	float alpha = border * dash;
	COLOR = vec4(border_color.rgb, border_color.a * (alpha + glow * (1.0 - alpha)));
}
