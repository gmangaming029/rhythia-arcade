shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;

uniform sampler2D video_texture : source_color, filter_linear;
uniform vec2 cursor_uv = vec2(-1.0);
uniform float cursor_radius = 0.05;

void fragment() {
	vec4 video = texture(video_texture, UV);
	float cursor_distance = length((UV - cursor_uv) * vec2(1.7778, 1.0));
	float cursor_fade = smoothstep(cursor_radius, cursor_radius * 2.0, cursor_distance);

	ALBEDO = video.rgb * mix(0.15, 1.0, cursor_fade);
}
