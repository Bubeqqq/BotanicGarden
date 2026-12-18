#[compute]
#version 450

struct MyDataStruct {
    uvec4 packedData;
};

layout(local_size_x = 8, local_size_y = 4, local_size_z = 8) in;

layout(set = 0, binding = 0, rgba16ui) uniform restrict readonly uimage3D input_img;
layout(set = 0, binding = 1, rgba16ui) uniform restrict writeonly uimage3D output_img;

layout(set = 0, binding = 2, std430) restrict buffer DataBuffer {
    MyDataStruct dataArray[];
};

layout(set = 0, binding = 3, std430) restrict coherent buffer PlantCounterBuffer {
    uint next_plant_id;
};

layout(set = 0, binding = 4, std430) restrict coherent buffer SimulationTimerBuffer {
    uint simulation_timer;
};

layout(set = 0, binding = 5, std430) restrict coherent buffer WeatherBuffer {
    // use (time & 1) for this tick
    uint steam_count[2];
    uint raining[2];
};

layout(push_constant, std430) uniform Params {
	uint frame_seed;
} params;

// Water params
const uint MAX_WATER_LEVEL = 5000u;
const uint TRANSFER_RATE = 5u;
const uint TICKS_BETWEEN_SOIL_DRYING = 3u;

// Plants dying
const uint TICKS_BETWEEN_PLANTS_DRYING = 3u;

// Grass
const uint TICKS_BETWEEN_GRASS_DRYING = 1u;
const uint WATER_PER_DRYING_IN_GRASS = 10u;


// Water index
const uint WATER_IDX = 3;

// Rain Settings
const float RAIN_MIN_STEAM_PER_REGION = float(128u * 128u);
const float RAIN_MAX_STEAM_PER_REGION = float(128u * 128u * 2u); // raczej *3u zeby pozwolic na rozprzestrzenianie

// Tools
#include "res://simulation/compute/common_utils.glslinc"

// Shaders for computations
#include "res://simulation/compute/gravity.glslinc"
#include "res://simulation/compute/air.glslinc"
#include "res://simulation/compute/steam.glslinc"
#include "res://simulation/compute/rain.glslinc"
#include "res://simulation/compute/water.glslinc"
#include "res://simulation/compute/flower.glslinc"
#include "res://simulation/compute/soil.glslinc"
#include "res://simulation/compute/falling_blocks.glslinc"
#include "res://simulation/compute/grass.glslinc"

uvec4 get_voxel(ivec3 pos, ivec3 grid_size) {
	if (pos.x < 0 || pos.x >= grid_size.x ||
		pos.y < 0 || pos.y >= grid_size.y ||
		pos.z < 0 || pos.z >= grid_size.z) {
		return uvec4(1, 0, 0, 0);
	}
	return imageLoad(input_img, pos);
}

void main() {
	ivec3 position = ivec3(gl_GlobalInvocationID.xyz);
	ivec3 grid_size = imageSize(input_img);

    // update raining state; only once
    if (position == ivec3(0,0,0)) {
        raining[curr_tick(simulation_timer)] = uint(is_raining(simulation_timer, grid_size));
        // is_raining just read last step's total; zero it so the next step can count into it.
        // Only this thread may read steam_count[prev]: other code must use was_raining().
        // (Done here instead of a BufferClear from C#: an unaligned clear removes the D3D12 device.)
        steam_count[prev_tick(simulation_timer)] = 0u;
    }
    
    if (position.x >= grid_size.x || position.y >= grid_size.y || position.z >= grid_size.z) { //if voxel is out of bounds
        return;
    }
  
	uvec4 current_value = get_voxel(position, grid_size);
    uint type = (current_value.r >> 11u) & 0x1Fu; //type of voxel
    uint index = current_value.r; //index in that type
    
    uvec4 new_value = uvec4(current_value.r, current_value.g, current_value.b ,current_value.a);
    
    //Types that don't requeire scanning
    
    if(type == 1){ //statics
        imageStore(output_img, position, new_value);
        return;
    }
    
    //types that requeire scanning 
    uvec4 neighbors[3][3][3];

    for (int dx = -1; dx <= 1; dx++) {
        for (int dy = -1; dy <= 1; dy++) {
            for (int dz = -1; dz <= 1; dz++) {
                ivec3 check_pos = position + ivec3(dx, dy, dz);
                uvec4 val = get_voxel(check_pos, grid_size);

                neighbors[dx + 1][dy + 1][dz + 1] = val;
            }
        }
    }
    //111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111
    // if a new block needs gravity add it here and to `common_utils.glslinc > check_gravity_effect`
    if(type == 0){ // Special voxels
        if(index == 0){ // Air
            new_value = calculate_air(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
        }else
            new_value = calculate_gravity_blocks(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
    }else if(type == 2){ // Plants
        new_value = calculate_flower(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
    }else if(type == 3){ // Soil
        new_value = calculate_soil(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
    }else if(type == 4){ // Falling Blocks
        new_value = calculate_gravity_blocks(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
    }else if(type == 5){ // Grass
        uvec4 air_val = calculate_air(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
        if (air_val.r != current_value.r) {
            new_value = air_val;
        } else {
            new_value = calculate_grass(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
        }
    }

    // if steam -> increase steam counter
    if (new_value.r == 4u) atomicAdd(steam_count[simulation_timer & 1u], 1u);

    imageStore(output_img, position, new_value);
}
