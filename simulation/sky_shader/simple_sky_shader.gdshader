shader_type sky;

uniform vec3 sky_top_color : source_color = vec3(0.031, 0.29, 1.0);
uniform vec3 sky_horizon_color : source_color = vec3(0.35, 0.65, 0.95);
uniform vec3 ground_color : source_color = vec3(0.0, 0.301, 0.687);

uniform float sky_curve : hint_range(0.05, 5.0) = 0.05;
uniform float horizon_offset : hint_range(-0.9, 0.9) = -0.15;

void sky() {
    float y = EYEDIR.y - horizon_offset;
    
    float up = clamp(y / (1.0 - horizon_offset), 0.0, 1.0);

    vec3 sky = mix(sky_horizon_color, sky_top_color, pow(up, sky_curve));

    vec3 base_color = mix(ground_color, sky, smoothstep(-0.01, 0.01, y));

    COLOR = base_color;
}