shader_type spatial;
render_mode unshaded, cull_front;

uniform isampler3D image : filter_nearest, repeat_disable;
uniform ivec3 grid_size = ivec3(128, 128, 128);
uniform vec3 box_size = vec3(6.4, 6.4, 6.4);

uniform bool transparent_soils = false;
uniform bool show_territories = false;
uniform bool show_water_levels = false;
uniform bool solid_steam = false;
uniform bool solid_rain = false; // not implemented

uniform sampler2D color_palette : source_color;
uniform usampler2D highlight_data;
varying vec3 local_camera_pos;
varying vec3 local_vertex_pos;
varying flat ivec3 chunk_global_origin;

// Steam (index 4) and rain (index 3) store a random 0..255 in .a (steam.glslinc, rain.glslinc,
// WorldGenerator). It picks a transparency option 0..4 with the distributions below, then an alpha.
float alpha_seed_unit(int a) {
    return (float(a) + 0.5) / 256.0;
}

int rain_option(int a) {
    float r = alpha_seed_unit(a);
    if (r < 0.70) return 1;
    if (r < 0.80) return 2;
    if (r < 0.99) return 3;
    return 4;
}

// floating: the steam moved last step (.g, its last y, differs from its y); otherwise it sits at the ceiling
int steam_option(int a, bool floating) {
    float r = alpha_seed_unit(a);
    if (floating) {
        if (r < 0.50) return 0;
        if (r < 0.85) return 1;
        if (r < 0.95) return 2;
        if (r < 0.99) return 3;
        return 4;
    }
    if (r < 0.50) return 0;
    if (r < 0.70) return 1;
    if (r < 0.80) return 2;
    if (r < 0.90) return 3;
    return 4;
}

float rain_alpha(ivec4 voxel) {
    if (solid_rain) return 1.0;
    if (voxel.b > 0) return 0.0;
    const float alphas[5] = float[5](0.00, 0.20, 0.25, 0.30, 0.40);
    return alphas[rain_option(voxel.a)];
}

float steam_alpha(ivec4 voxel, ivec3 pos) {
    if (solid_steam) return 1.0;
    if (voxel.b > 0) return 0.0; // rain transparency override
    const float alphas[5] = float[5](0.00, 0.01, 0.02, 0.10, 0.20);
    return alphas[steam_option(voxel.a, voxel.g != pos.y)];
}

// Steam whose alpha is 0 is invisible unless solid_steam is on
bool is_solid(ivec4 voxel, ivec3 pos) {
    int state = voxel.r;
    return state > 1 && !(state == 4 && steam_alpha(voxel, pos) == 0.0);
}

uint pcg_hash(uint seed) {
    uint state = seed * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}

float rand_fast(uvec3 pos, uint frame_seed) {
    uint seed = pos.x * 1664525u + pos.y * 1013904223u + pos.z * 374761393u + frame_seed * 2246822519u;
    return float(pcg_hash(seed)) * (1.0 / 4294967295.0);
}

void vertex() {
    mat4 inverse_pos = inverse(MODEL_MATRIX);

    vec3 cam_world = INV_VIEW_MATRIX[3].xyz;
    vec3 local_camera = (inverse_pos * vec4(cam_world, 1.0)).xyz;

    local_camera_pos = (local_camera / box_size + 0.5) * vec3(grid_size);
    local_vertex_pos = (VERTEX / box_size + 0.5) * vec3(grid_size);

    vec3 world_pos = MODEL_MATRIX[3].xyz;
    vec3 chunk_corner = world_pos - (box_size / 2.0);
    chunk_global_origin = ivec3(round(chunk_corner / box_size)) * grid_size;
}

//Slab Method
vec2 intersect_box(vec3 orig, vec3 inv_dir, vec3 b_min, vec3 b_max) {
    vec3 t0 = (b_min - orig) * inv_dir;
    vec3 t1 = (b_max - orig) * inv_dir;
    vec3 tmin = min(t0, t1);
    vec3 tmax = max(t0, t1);
    float near = max(max(tmin.x, tmin.y), tmin.z);
    float far = min(min(tmax.x, tmax.y), tmax.z);
    return vec2(near, far);
}

bool check_highlight(ivec3 voxel_pos, uvec4 hl) {
    if (hl.w == 0u) return false;

    ivec3 center = ivec3(hl.xyz);
    int r = int(hl.w) - 1;

    if (r == 0) {
        return voxel_pos == center;
    }

    int dx = voxel_pos.x - center.x;
    int dz = voxel_pos.z - center.z;
    int dy = abs(voxel_pos.y - center.y);

    if (dy <= r + 2) {
        int dist_sq = dx * dx + dz * dz;
        int r_sq = r * r;

        if (dist_sq <= r_sq) {
            bool is_center = (dist_sq == 0);
            bool is_border =
                ((dx + 1) * (dx + 1) + dz * dz > r_sq) ||
                ((dx - 1) * (dx - 1) + dz * dz > r_sq) ||
                (dx * dx + (dz + 1) * (dz + 1) > r_sq) ||
                (dx * dx + (dz - 1) * (dz - 1) > r_sq);

            return is_center || is_border;
        }
    }
    return false;
}

vec4 add_colors(vec4 accum, vec4 src) {
    float weight = src.a * (1.0 - accum.a);
    accum.rgb += src.rgb * weight;
    accum.a += weight;
    return accum;
}

vec3 hsv2rgb(vec3 c) {
    vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

vec3 high_contrast_color(uint idx) {
    const float GOLDEN_RATIO_CONJUGATE = 0.61803398875;
    float hue = fract(float(idx) * GOLDEN_RATIO_CONJUGATE);
    float parity = float(idx & 1u);
    float sat = mix(0.85, 1.0, 1.0 - parity * 0.5);
    float val = mix(1.0, 0.78, parity);
    return hsv2rgb(vec3(hue, sat, val));
}

uint is_soil_next_to_seed(uint a_channel) {
    return bitfieldExtract(a_channel, 0, 1);
}

int get_soil_water(int a_channel) {
    return bitfieldExtract(a_channel, 1, 15);
}

void fragment() {
    vec3 ray_dir = normalize(local_vertex_pos - local_camera_pos);
    vec3 inv_dir = 1.0 / max(abs(ray_dir), vec3(1e-5)) * sign(ray_dir);

    vec2 hit = intersect_box(local_camera_pos, inv_dir, vec3(0.0), vec3(grid_size));

    if (hit.x > hit.y || hit.y < 0.0) {
        discard;
    }

    float start = max(hit.x, 0.0);
    vec3 current_pos = local_camera_pos + ray_dir * (start + 0.001);

    ivec3 map_pos = clamp(ivec3(floor(current_pos)), ivec3(0), grid_size - 1);
    vec3 delta_dist = abs(inv_dir);
    ivec3 ray_step = ivec3(sign(ray_dir));
    vec3 side_dist = (sign(ray_dir) * (vec3(map_pos) - current_pos) + (sign(ray_dir) * 0.5) + 0.5) * delta_dist;

    vec3 mask = vec3(0.0, 1.0, 0.0);
    if (hit.x > 0.0) {
        vec3 t0 = (vec3(0.0) - local_camera_pos) * inv_dir;
        vec3 t1 = (vec3(grid_size) - local_camera_pos) * inv_dir;
        vec3 tmin = min(t0, t1);
        mask = step(tmin.yzx, tmin.xyz) * step(tmin.zxy, tmin.xyz);
    }

    uvec4 hl = texelFetch(highlight_data, ivec2(0, 0), 0);
    vec4 actual_color = vec4(0.0);

    for (int i = 0; i < 384; i++) {
        if (any(lessThan(vec3(map_pos), vec3(0.0))) || any(greaterThanEqual(vec3(map_pos), vec3(grid_size)))) {
            break;
        }


        ivec3 global_voxel = chunk_global_origin + map_pos;

        float r = rand_fast(uvec3(global_voxel.rgb), 1u) / 3.0;

        ivec4 voxel = texelFetch(image, global_voxel, 0);

        int state = voxel.r;
        int g_factor = voxel.g;
        int b_factor = voxel.b;
        int a_factor = voxel.a;

        if (is_solid(voxel, global_voxel)) {
            int x = state % 256;
            int y = state / 256;
            vec4 color = texelFetch(color_palette, ivec2(x, y), 0);
            int type = (state >> 11) & 0x1F;

            if(type == 3){ // Toogle for transparent soils
                if(transparent_soils){
                    color.a = 0.01;
                }

                //Change color for plant territories
                if(g_factor > 1 && show_territories){
                    color = vec4(high_contrast_color(uint(g_factor)), color.a);
                }
                
                int water_level = get_soil_water(a_factor);
                //Change color to show water levels
                if(water_level > 1 && show_water_levels){
                    color = vec4(0.0, 0.0, float(water_level) / 10000.0, color.a);
                }
                
                // green soil under grass 
                if(!show_territories && !show_water_levels){
                    if(is_soil_next_to_seed(uint(a_factor)) == 1u){
                    color = vec4(0.1373, 0.5137, 0.1569, color.a);
                }
            }
            }else if(type == 5){
                if(transparent_soils || show_water_levels || show_territories){
                    //color.a = 0.01;
                }
            }else if(type == 2){
                //Change color to show water levels
                if(a_factor > 1 && show_water_levels){
                    color = vec4(0.0, 0.0, float(a_factor) / 10000.0, color.a);
                }
            }else if(state == 3){
                color.a = rain_alpha(voxel);
            }else if(state == 4){
                color.a = steam_alpha(voxel, global_voxel);
            }

            if (color.a > 0.0) {
                float shade = mask.x * 0.8 + mask.y * 1.0 + mask.z * 0.6;
                color.rgb *= shade;

                if (check_highlight(global_voxel, hl)) {
                    color.rgb = mix(color.rgb, vec3(1.0, 1.0, 0.5), 0.35);
                }

                actual_color = add_colors(actual_color, color * (1.0 + vec4(r, r, r, 0.0)));

                if (actual_color.a >= 0.995) {
                    actual_color.a = 1.0;
                    break;
                }
            }
        }

        mask = step(side_dist.xyz, min(side_dist.yzx, side_dist.zxy));
        side_dist += mask * delta_dist;
        map_pos += ivec3(mask) * ray_step;
    }

    if (actual_color.a <= 0.001) {
        discard;
    }

    ALBEDO = actual_color.rgb / actual_color.a;
    ALPHA = actual_color.a;
}