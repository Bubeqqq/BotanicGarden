shader_type sky;

uniform vec3 sky_color : source_color = vec3(0.012, 0.188, 0.665);

void sky() {
    COLOR = sky_color;
}