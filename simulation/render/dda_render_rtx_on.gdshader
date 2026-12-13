shader_type spatial;
render_mode unshaded, cull_front;

uniform isampler3D image : filter_nearest, repeat_disable;
uniform ivec3 grid_size = ivec3(32, 32, 32);
uniform vec3 box_size = vec3(3.2, 3.2, 3.2);

uniform bool transparent_soils = false;
uniform bool show_territories = false;
uniform bool show_water_levels = false;

uniform sampler2D color_palette : source_color;
uniform usampler2D highlight_data;

group_uniforms lighting;
uniform vec3 sun_direction = vec3(-0.35, 0.40, -0.85);
uniform vec3 sun_color : source_color = vec3(0.82, 0.85, 0.88);
uniform float sun_strength : hint_range(0.0, 2.5) = 1.85;
uniform vec3 ambient_color : source_color = vec3(0.32, 0.36, 0.42);
uniform float plant_glow : hint_range(0.0, 1.0) = 0.25;
uniform bool enable_sun_shadows = true;
uniform int shadow_steps : hint_range(8, 64) = 36;
uniform float water_shadow_absorption : hint_range(0.0, 1.0) = 0.15;

varying vec3 local_camera_pos;
varying vec3 local_vertex_pos;
varying flat ivec3 chunk_global_origin;

bool is_solid(int state) {
    return state > 1;
}

bool out_of_bounds(ivec3 p, ivec3 size) {
    return p.x < 0 || p.y < 0 || p.z < 0 || p.x >= size.x || p.y >= size.y || p.z >= size.z;
}

// Voxel alpha for shadows and AO
float get_shadow_alpha(int state) {
    if (!is_solid(state)) return 0.0;
    int type = (state >> 11) & 0x1F;
    if (transparent_soils && type == 3) return 0.0;
    return texelFetch(color_palette, ivec2(state % 256, state / 256), 0).a;
}

bool casts_ao(int state) {
    return get_shadow_alpha(state) > 0.5;
}

// Voxel alpha as the fragment loop blends it (transparent soils are 0.01 there, not 0)
float get_render_alpha(int state) {
    if (!is_solid(state)) return 0.0;
    int type = (state >> 11) & 0x1F;
    if (transparent_soils && type == 3) return 0.01;
    return texelFetch(color_palette, ivec2(state % 256, state / 256), 0).a;
}

// Each chunk composites only its own part of the ray, starting from zero. Walk back from
// where the ray enters this chunk (global voxel coords) toward the camera, through the
// unbroken run of non-air voxels just in front of it, and return the light that run lets
// through. Stops at air, at the camera (max_dist), or when almost nothing is left.
// Capped at 64 voxels: enough for water (0.92^64 < 0.005), not for transparent soils.
float prior_transmittance(vec3 origin, ivec3 start_voxel, vec3 ray_dir, float max_dist, ivec3 world_size) {
    vec3 dir = -ray_dir;
    vec3 safe_dir = vec3(
        abs(dir.x) < 1e-5 ? 1e-5 : dir.x,
        abs(dir.y) < 1e-5 ? 1e-5 : dir.y,
        abs(dir.z) < 1e-5 ? 1e-5 : dir.z
    );
    vec3 inv_dir = 1.0 / safe_dir;
    ivec3 map_pos = start_voxel;
    vec3 delta_dist = abs(inv_dir);
    ivec3 ray_step = ivec3(sign(safe_dir));
    vec3 side_dist = (sign(safe_dir) * (vec3(map_pos) - origin) + (sign(safe_dir) * 0.5) + 0.5) * delta_dist;

    float trans = 1.0;
    for (int s = 0; s < 64; s++) {
        // Distance back to where the next voxel starts; past the camera means we're done
        if (min(side_dist.x, min(side_dist.y, side_dist.z)) >= max_dist) {
            break;
        }
        vec3 m = step(side_dist.xyz, min(side_dist.yzx, side_dist.zxy));
        side_dist += m * delta_dist;
        map_pos += ivec3(m) * ray_step;

        if (out_of_bounds(map_pos, world_size)) {
            break;
        }
        int st = texelFetch(image, map_pos, 0).r;
        if (!is_solid(st)) {
            break;
        }
        trans *= 1.0 - get_render_alpha(st);
        if (trans < 0.005) {
            return 0.0;
        }
    }
    return trans;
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

// Slab Method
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

// prior_trans: light left after the voxels in front of this chunk (see prior_transmittance),
// so the depth fog continues across chunk borders instead of restarting in every chunk.
vec4 add_colors(vec4 accum, vec4 src, float prior_trans) {
    float weight = src.a * (1.0 - accum.a);
    float trans = prior_trans * (1.0 - accum.a);
    float depth_fog_multiplier = trans * trans;
    accum.rgb += src.rgb * weight * depth_fog_multiplier;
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

// DDA shadow ray toward the sun (with absorption for transparent voxels)
float trace_sun_shadow(vec3 origin, vec3 dir, ivec3 world_size) {
    vec3 safe_dir = vec3(
        abs(dir.x) < 1e-5 ? 1e-5 : dir.x,
        abs(dir.y) < 1e-5 ? 1e-5 : dir.y,
        abs(dir.z) < 1e-5 ? 1e-5 : dir.z
    );
    vec3 inv_dir = 1.0 / safe_dir;
    ivec3 map_pos = ivec3(floor(origin));
    vec3 delta_dist = abs(inv_dir);
    ivec3 ray_step = ivec3(sign(safe_dir));
    vec3 side_dist = (sign(safe_dir) * (vec3(map_pos) - origin) + (sign(safe_dir) * 0.5) + 0.5) * delta_dist;

    float light = 1.0;

    for (int s = 0; s < shadow_steps; s++) {
        if (out_of_bounds(map_pos, world_size)) {
            return light;
        }
        int st = texelFetch(image, map_pos, 0).r;
        float alpha = get_shadow_alpha(st);
        if (alpha > 0.5) {
            return 0.0;
        } else if (alpha > 0.0) {
            light *= (1.0 - alpha * water_shadow_absorption);
            if (light < 0.05) {
                return 0.0;
            }
        }
        vec3 m = step(side_dist.xyz, min(side_dist.yzx, side_dist.zxy));
        side_dist += m * delta_dist;
        map_pos += ivec3(m) * ray_step;
    }
    return light;
}

// Approximate ambient occlusion from 4 face neighbors
float compute_voxel_ao(ivec3 voxel_pos, vec3 normal, ivec3 world_size) {
    ivec3 n = ivec3(round(normal));
    ivec3 base = voxel_pos + n;
    ivec3 t1 = ivec3(n.y, n.z, n.x);
    ivec3 t2 = ivec3(n.z, n.x, n.y);

    ivec3 offsets[4] = ivec3[4](t1, -t1, t2, -t2);
    float occ = 0.0;
    for (int k = 0; k < 4; k++) {
        ivec3 p = base + offsets[k];
        if (!out_of_bounds(p, world_size)) {
            if (casts_ao(texelFetch(image, p, 0).r)) {
                occ += 1.0;
            }
        }
    }
    return mix(1.0, 0.55, occ * 0.25);
}

uint is_soil_next_to_seed(uint a_channel) {
    return bitfieldExtract(a_channel, 0, 1);
}

void fragment() {
    vec3 ray_dir = normalize(local_vertex_pos - local_camera_pos);
    vec3 safe_ray = vec3(
        abs(ray_dir.x) < 1e-5 ? 1e-5 : ray_dir.x,
        abs(ray_dir.y) < 1e-5 ? 1e-5 : ray_dir.y,
        abs(ray_dir.z) < 1e-5 ? 1e-5 : ray_dir.z
    );
    vec3 inv_dir = 1.0 / safe_ray;

    vec2 hit = intersect_box(local_camera_pos, inv_dir, vec3(0.0), vec3(grid_size));
    if (hit.x > hit.y || hit.y < 0.0) {
        discard;
    }

    float start = max(hit.x, 0.0);
    vec3 current_pos = local_camera_pos + ray_dir * (start + 0.001);

    ivec3 map_pos = clamp(ivec3(floor(current_pos)), ivec3(0), grid_size - 1);
    vec3 delta_dist = abs(inv_dir);
    ivec3 ray_step = ivec3(sign(safe_ray));
    vec3 side_dist = (sign(safe_ray) * (vec3(map_pos) - current_pos) + (sign(safe_ray) * 0.5) + 0.5) * delta_dist;

    vec3 mask = vec3(0.0, 1.0, 0.0);
    if (hit.x > 0.0) {
        vec3 t0 = (vec3(0.0) - local_camera_pos) * inv_dir;
        vec3 t1 = (vec3(grid_size) - local_camera_pos) * inv_dir;
        vec3 tmin = min(t0, t1);
        mask = step(tmin.yzx, tmin.xyz) * step(tmin.zxy, tmin.xyz);
    }

    ivec3 world_size = textureSize(image, 0);
    vec3 sun_dir = normalize(sun_direction);

    uvec4 hl = texelFetch(highlight_data, ivec2(0, 0), 0);
    vec4 actual_color = vec4(0.0);

    // Ray enters this chunk from another one: carry over the fog of the water in front of it
    float prior_trans = 1.0;
    if (hit.x > 0.0) {
        vec3 entry_global = vec3(chunk_global_origin) + current_pos;
        prior_trans = prior_transmittance(entry_global, chunk_global_origin + map_pos, ray_dir, start, world_size);
    }

    float dist_from_start = 0.0;
    bool prev_transparent = false;
    int prev_type = -1;
    float last_water_shadow = 1.0;

    for (int i = 0; i < 384; i++) {
        if (out_of_bounds(map_pos, grid_size)) {
            break;
        }

        ivec3 global_voxel = chunk_global_origin + map_pos;
        ivec4 voxel = texelFetch(image, global_voxel, 0);

        int state = voxel.r;
        int g_factor = voxel.g;
        int a_factor = voxel.a;

        if (is_solid(state)) {
            int x = state % 256;
            int y = state / 256;
            vec4 color = texelFetch(color_palette, ivec2(x, y), 0);
            int type = (state >> 11) & 0x1F;

            if (type == 3) { // Toggle for transparent soils
                if (transparent_soils) {
                    color.a = 0.01;
                }

                // Change color for plant territories
                if (g_factor > 1 && show_territories) {
                    color = vec4(high_contrast_color(uint(g_factor)), color.a);
                }

                //Change color to show water levels
                if(a_factor > 1 && show_water_levels){
                    color = vec4(0.0, 0.0, float(a_factor) / 10000.0, color.a);
                }

                // green soil under grass 
                if(is_soil_next_to_seed(uint(a_factor)) == 1u){
                    color = vec4(0.1373, 0.5137, 0.1569, color.a);
                }
            }

            if (color.a > 0.0) {
                bool is_opaque = color.a > 0.5;

                // Distance from camera to ray hit
                float t_hit = start + 0.001 + dist_from_start;
                vec3 normal = normalize(-mask * vec3(ray_step));

                // Check if ray is still inside the same transparent medium
                bool is_same_medium = false;
                if (!is_opaque) {
                    if (i == 0 && hit.x > 0.0) {
                        ivec3 outside_voxel = global_voxel + ivec3(round(normal));
                        if (!out_of_bounds(outside_voxel, world_size)) {
                            int out_state = texelFetch(image, outside_voxel, 0).r;
                            if (is_solid(out_state) && (((out_state >> 11) & 0x1F) == type)) {
                                is_same_medium = true;
                            }
                        }
                    } else if (prev_transparent && prev_type == type) {
                        is_same_medium = true;
                    }
                }

                vec3 lighting;

                if (is_same_medium) {
                    if (i == 0 && enable_sun_shadows) {
                        vec3 hit_global = vec3(chunk_global_origin) + local_camera_pos + ray_dir * (t_hit + 0.02);
                        last_water_shadow = trace_sun_shadow(hit_global, sun_dir, world_size);
                    }
                    // Smooth volume lighting without internal face seams
                    lighting = ambient_color * vec3(1.5) + sun_color * (sun_strength * 0.45 * last_water_shadow);
                } else {
                    // Directional ambient (brighter on top faces)
                    vec3 ambient = ambient_color * mix(0.7, 1.15, normal.y * 0.5 + 0.5);

                    // Direct sunlight
                    float ndotl = max(dot(normal, sun_dir), 0.0);
                    float rim = pow(1.0 - max(dot(normal, -ray_dir), 0.0), 3.0) * max(dot(ray_dir, sun_dir) * 0.5 + 0.5, 0.0);

                    float shadow = 1.0;
                    float ao = 1.0;

                    // AO and shadows
                    if (is_opaque) {
                        ao = compute_voxel_ao(global_voxel, normal, world_size);
                        if (enable_sun_shadows && ndotl > 0.01) {
                            vec3 hit_global = vec3(chunk_global_origin) + local_camera_pos + ray_dir * t_hit;
                            shadow = trace_sun_shadow(hit_global + normal * 0.02, sun_dir, world_size);
                        }
                    } else if (enable_sun_shadows) {
                        // Shadows cast onto transparent surfaces
                        vec3 hit_global = vec3(chunk_global_origin) + local_camera_pos + ray_dir * t_hit;
                        shadow = trace_sun_shadow(hit_global + normal * 0.02, sun_dir, world_size);
                        last_water_shadow = shadow;
                    }

                    vec3 direct_sun = sun_color * (ndotl * sun_strength * shadow + rim * 0.15 * shadow);
                    lighting = ambient * ao * vec3(1.5) + direct_sun;
                }

                // Random range on colors
                float r = (rand_fast(uvec3(global_voxel), 1u) - 0.5) * 0.14;
                vec3 base_albedo = color.rgb * (1.0 + r);

                vec3 lit_rgb = base_albedo * lighting;

                // Plants should be more visible
                if (type == 2 && plant_glow > 0.0) {
                    lit_rgb += base_albedo * plant_glow;
                }

                if (check_highlight(global_voxel, hl)) {
                    lit_rgb = mix(lit_rgb, vec3(1.0, 1.0, 0.5), 0.45);
                }

                actual_color = add_colors(actual_color, vec4(lit_rgb, color.a), prior_trans);

                if (actual_color.a >= 0.995) {
                    actual_color.a = 1.0;
                    break;
                }

                prev_transparent = !is_opaque;
                prev_type = type;
            } else {
                prev_transparent = false;
                prev_type = -1;
            }
        } else {
            prev_transparent = false;
            prev_type = -1;
        }

        mask = step(side_dist.xyz, min(side_dist.yzx, side_dist.zxy));
        dist_from_start = min(side_dist.x, min(side_dist.y, side_dist.z));
        side_dist += mask * delta_dist;
        map_pos += ivec3(mask) * ray_step;
    }

    if (actual_color.a <= 0.001) {
        discard;
    }

    ALBEDO = actual_color.rgb / actual_color.a;
    ALPHA = actual_color.a;
}