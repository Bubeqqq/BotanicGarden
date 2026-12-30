#[compute]
#version 450

layout(local_size_x = 1, local_size_y = 1, local_size_z = 1) in;

layout(rgba16ui, set = 0, binding = 0) uniform uimage3D voxel_map;
layout(rgba16ui, set = 0, binding = 1) uniform writeonly uimage2D highlight_map;

layout(push_constant, std430) uniform Params {
    vec3 ray_start;
    float max_dist;
    vec3 ray_dir;
    int action_type;
    int radius;
    float seed;
    float density;
    float pad0;
} params;

float hash3(vec3 p) {
    return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453123);
}

bool is_solid_voxel(uvec4 state) {
    return state.r > 1u && !(state.r == 4u && state.a == 0u);
}

bool is_inside(ivec3 pos, ivec3 grid_size) {
    return all(greaterThanEqual(pos, ivec3(0))) && all(lessThan(pos, grid_size));
}

void main() {
    imageStore(highlight_map, ivec2(0, 0), uvec4(0u, 0u, 0u, 0u));

    vec3 ray_dir = params.ray_dir;
    if (length(ray_dir) < 0.001) return;
    ray_dir = normalize(ray_dir);

    vec3 start_pos = params.ray_start;
    vec3 map_pos = floor(start_pos);
    vec3 ray_step = sign(ray_dir);

    vec3 delta_dist = abs(1.0 / max(abs(ray_dir), vec3(1e-6)));
    vec3 side_dist = (sign(ray_dir) * (map_pos - start_pos) + (sign(ray_dir) * 0.5) + 0.5) * delta_dist;

    ivec3 previous_pos = ivec3(map_pos);
    ivec3 grid_size = imageSize(voxel_map);

    for (int i = 0; i < int(params.max_dist); i++) {
        ivec3 imap_pos = ivec3(map_pos);

        if (is_inside(imap_pos, grid_size)) {
            uvec4 state = imageLoad(voxel_map, imap_pos);

            if (is_solid_voxel(state)) {
                imageStore(
                    highlight_map,
                    ivec2(0, 0),
                    uvec4(uint(imap_pos.x), uint(imap_pos.y), uint(imap_pos.z), uint(params.radius + 1))
                );

                if (params.action_type == 0) {
                    if (params.radius <= 0) {
                        imageStore(voxel_map, imap_pos, uvec4(0u, 0u, 0u, 0u));
                    } else {
                        int r = params.radius;
                        for (int dx = -r; dx <= r; dx++) {
                            for (int dy = -r; dy <= r; dy++) {
                                for (int dz = -r; dz <= r; dz++) {
                                    if (dx * dx + dy * dy + dz * dz > r * r) continue;

                                    ivec3 target_pos = imap_pos + ivec3(dx, dy, dz);
                                    if (is_inside(target_pos, grid_size)) {
                                        imageStore(voxel_map, target_pos, uvec4(0u, 0u, 0u, 0u));
                                    }
                                }
                            }
                        }
                    }
                } else if (params.action_type > 0) {
                    if (params.radius <= 0) {
                        if (is_inside(previous_pos, grid_size)) {
                            imageStore(voxel_map, previous_pos, uvec4(uint(params.action_type), 1u, 1u, 1u));
                        }
                    } else {
                        ivec3 n = previous_pos - imap_pos;
                        if (n.x == 0 && n.y == 0 && n.z == 0) {
                            break;
                        }

                        ivec3 t1;
                        ivec3 t2;
                        if (n.y != 0) {
                            t1 = ivec3(1, 0, 0);
                            t2 = ivec3(0, 0, 1);
                        } else if (n.x != 0) {
                            t1 = ivec3(0, 1, 0);
                            t2 = ivec3(0, 0, 1);
                        } else {
                            t1 = ivec3(1, 0, 0);
                            t2 = ivec3(0, 1, 0);
                        }

                        int r = params.radius;
                        for (int du = -r; du <= r; du++) {
                            for (int dv = -r; dv <= r; dv++) {
                                if (du * du + dv * dv > r * r) continue;

                                ivec3 base_pos = imap_pos + t1 * du + t2 * dv;
                                if (hash3(vec3(base_pos) + vec3(params.seed)) > params.density) continue;

                                for (int d = r + 2; d >= -(r + 2); d--) {
                                    ivec3 check_pos = base_pos + n * d;
                                    if (!is_inside(check_pos, grid_size)) continue;

                                    uvec4 col_state = imageLoad(voxel_map, check_pos);
                                    if (is_solid_voxel(col_state)) {
                                        ivec3 target_pos = check_pos + n;
                                        if (is_inside(target_pos, grid_size)) {
                                            uvec4 front_state = imageLoad(voxel_map, target_pos);
                                            if (front_state.r == 0u) {
                                                imageStore(voxel_map, target_pos, uvec4(uint(params.action_type), 1u, 1u, 1u));
                                            }
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                break;
            }
        }

        previous_pos = imap_pos;

        if (side_dist.x < side_dist.y && side_dist.x < side_dist.z) {
            side_dist.x += delta_dist.x;
            map_pos.x += ray_step.x;
        } else if (side_dist.y < side_dist.z) {
            side_dist.y += delta_dist.y;
            map_pos.y += ray_step.y;
        } else {
            side_dist.z += delta_dist.z;
            map_pos.z += ray_step.z;
        }
    }
}
