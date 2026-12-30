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
    uint steam_count[2];
    uint raining[2];
};

layout(push_constant, std430) uniform Params {
	uint frame_seed;
} params;

// Constants
#include "res://simulation/compute/global_constants.glslinc"

// Utils
#include "res://simulation/compute/common_utils.glslinc"

#include "res://simulation/compute/bees/bees_utils.glslinc"
#include "res://simulation/compute/grass/grass_utils.glslinc"
#include "res://simulation/compute/plants/flower_utils.glslinc"
#include "res://simulation/compute/soils/soil_utils.glslinc"
#include "res://simulation/compute/special_voxels/air/air_utils.glslinc"

// Shaders for computations

// SPECIAL

// Gravity
#include "res://simulation/compute/special_voxels/gravity/gravity.glslinc"

// Air
#include "res://simulation/compute/special_voxels/air/air.glslinc"

// Steam
#include "res://simulation/compute/special_voxels/steam/steam.glslinc"

// Rain
#include "res://simulation/compute/special_voxels/rain/rain.glslinc"

// Water
#include "res://simulation/compute/special_voxels/water/water.glslinc"

// TYPES

// Plants
#include "res://simulation/compute/plants/flower.glslinc"

// Soil
#include "res://simulation/compute/soils/soil.glslinc"

// Falling blocks
#include "res://simulation/compute/falling_blocks/falling_blocks.glslinc"

// Grass
#include "res://simulation/compute/grass/grass.glslinc"


uvec4 get_voxel(ivec3 pos, ivec3 grid_size) {
	if (pos.x < 0 || pos.x >= grid_size.x ||
		pos.y < 0 || pos.y >= grid_size.y ||
		pos.z < 0 || pos.z >= grid_size.z) {
		return uvec4(1, 0, 0, 0);
	}
	return imageLoad(input_img, pos);
}

void update_weather(ivec3 position, ivec3 grid_size){
    if (position == ivec3(0,0,0)) {
        raining[next_tick(simulation_timer)] = uint(will_rain(simulation_timer, grid_size));
        steam_count[next_tick(simulation_timer)] = 0u;
    }
}

uvec4[3][3][3] get_neighbors(ivec3 position, ivec3 grid_size){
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
    
    return neighbors;
}

uvec4 update_voxel(uvec4[3][3][3] neighbors, uint type, uint index){
    uvec4 new_value = neighbors[1][1][1];
    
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
        new_value = calculate_grass(neighbors, gl_GlobalInvocationID.xyz, params.frame_seed, simulation_timer);
    }
    
    return new_value;
}

void main() {
	ivec3 position = ivec3(gl_GlobalInvocationID.xyz);
	ivec3 grid_size = imageSize(input_img);

    update_weather(position, grid_size);
    
    if (position.x >= grid_size.x || position.y >= grid_size.y || position.z >= grid_size.z) { //if voxel is out of bounds
        return;
    }
  
	uvec4 current_value = get_voxel(position, grid_size);
    uint type = get_type(current_value.r); //type of voxel
    uint index = current_value.r; //index in that type
    
    //Types that don't requeire scanning
    
    if(type == 1){ //statics
        imageStore(output_img, position, current_value);
        return;
    }
    
    //types that require scanning 
    uvec4 neighbors[3][3][3] = get_neighbors(position, grid_size);
    uvec4 new_value = update_voxel(neighbors, type, index);
    

    // Count the steam this step produces into the next step's slot; will_rain reads it next step.
    if (new_value.r == 4u) atomicAdd(steam_count[next_tick(simulation_timer)], 1u);

    imageStore(output_img, position, new_value);
}
