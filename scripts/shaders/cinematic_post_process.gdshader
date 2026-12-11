shader_type canvas_item;
render_mode unshaded, blend_disabled;

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
uniform float vignette_strength : hint_range(0.0, 1.0) = 0.0;
uniform float film_grain_strength : hint_range(0.0, 0.25) = 0.0;
uniform float chromatic_aberration : hint_range(0.0, 1.0) = 0.0;
uniform float letterbox_amount : hint_range(0.0, 0.14) = 0.0;
uniform float color_grading : hint_range(0.0, 1.0) = 0.0;
uniform float bloom_strength : hint_range(0.0, 1.0) = 0.0;
uniform float emissive_bloom_strength : hint_range(0.0, 1.0) = 0.0;
uniform float lens_flare_strength : hint_range(0.0, 1.0) = 0.0;
uniform float lens_distortion : hint_range(-0.5, 0.5) = 0.0;

vec3 bright_pass(vec2 uv, float threshold) {
	vec3 sample_color = texture(screen_texture, clamp(uv, vec2(0.0), vec2(1.0))).rgb;
	float brightness = max(sample_color.r, max(sample_color.g, sample_color.b));
	return sample_color * smoothstep(threshold, threshold + 0.15, brightness);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	float aspect = SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	vec2 centered = uv - vec2(0.5);
	vec2 distorted = vec2(centered.x * aspect, centered.y);
	distorted *= 1.0 + lens_distortion * dot(distorted, distorted);
	uv = vec2(distorted.x / aspect, distorted.y) + vec2(0.5);

	vec2 radial = uv - vec2(0.5);
	vec2 channel_offset = radial * chromatic_aberration * 0.008;
	vec3 color = vec3(
		texture(screen_texture, clamp(uv + channel_offset, vec2(0.0), vec2(1.0))).r,
		texture(screen_texture, clamp(uv, vec2(0.0), vec2(1.0))).g,
		texture(screen_texture, clamp(uv - channel_offset, vec2(0.0), vec2(1.0))).b
	);

	if (bloom_strength > 0.0) {
		vec2 offset = SCREEN_PIXEL_SIZE * 3.0;
		vec3 glow =
			bright_pass(uv + vec2(offset.x, 0.0), 0.62)
			+ bright_pass(uv - vec2(offset.x, 0.0), 0.62)
			+ bright_pass(uv + vec2(0.0, offset.y), 0.62)
			+ bright_pass(uv - vec2(0.0, offset.y), 0.62);
		color += glow * bloom_strength * 0.11;
	}

	if (emissive_bloom_strength > 0.0) {
		vec2 offset = SCREEN_PIXEL_SIZE * 1.5;
		vec3 glow =
			bright_pass(uv + vec2(offset.x, 0.0), 0.86)
			+ bright_pass(uv - vec2(offset.x, 0.0), 0.86)
			+ bright_pass(uv + vec2(0.0, offset.y), 0.86)
			+ bright_pass(uv - vec2(0.0, offset.y), 0.86);
		color += glow * emissive_bloom_strength * 0.18;
	}

	if (lens_flare_strength > 0.0) {
		vec2 mirrored_uv = vec2(0.5) - (uv - vec2(0.5)) * 1.6;
		vec3 ghost_color = bright_pass(mirrored_uv, 0.78);
		vec3 streak_color = bright_pass(vec2(uv.x, 0.5), 0.78);
		float halo = exp(-length(radial) * 4.0);
		float streak = exp(-abs(uv.y - 0.5) * 240.0);
		color += vec3(1.0, 0.86, 0.68) * (ghost_color.r * halo + streak_color.r * streak * 0.2) * lens_flare_strength * 0.35;
	}

	if (color_grading > 0.0) {
		float luminance = dot(color, vec3(0.2126, 0.7152, 0.0722));
		color = mix(vec3(luminance), color, 1.0 + color_grading * 0.12);
		color = (color - vec3(0.5)) * (1.0 + color_grading * 0.1) + vec3(0.5);
		color.r += luminance * color_grading * 0.025;
		color.b -= luminance * color_grading * 0.02;
	}

	if (vignette_strength > 0.0) {
		float edge_distance = length(radial * vec2(aspect, 1.0));
		float vignette = smoothstep(0.28, 0.82, edge_distance * 1.25);
		color *= 1.0 - vignette * vignette_strength * 0.72;
	}

	if (film_grain_strength > 0.0) {
		float noise = fract(sin(dot(FRAGCOORD.xy + vec2(TIME * 59.0), vec2(12.9898, 78.233))) * 43758.5453);
		color += (noise - 0.5) * film_grain_strength * 0.35;
	}

	if (abs(lens_distortion) > 0.001 && (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)) {
		color = vec3(0.0);
	}

	if (letterbox_amount > 0.0 && (SCREEN_UV.y < letterbox_amount || SCREEN_UV.y > 1.0 - letterbox_amount)) {
		color = vec3(0.0);
	}

	COLOR = vec4(max(color, vec3(0.0)), 1.0);
}
