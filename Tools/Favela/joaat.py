def joaat(s):
    h = 0
    for c in s.lower().encode('utf-8'):
        h = (h + c) & 0xFFFFFFFF; h = (h + (h << 10)) & 0xFFFFFFFF; h ^= h >> 6
    h = (h + (h << 3)) & 0xFFFFFFFF; h ^= h >> 11; h = (h + (h << 15)) & 0xFFFFFFFF
    return h
SHADERS = """default normal normal_spec spec normal_spec_decal decal decal_dirt decal_normal_only decal_tnt emissive emissivenight emissive_alpha emissivenight_alpha emissivestrong
cutout cutout_fence cutout_fence_normal cutout_hard normal_cutout normal_spec_cutout spec_cutout normal_decal normal_alpha normal_spec_alpha alpha glass glass_pv glass_pv_env glass_env glass_spec glass_normal_spec_reflect
normal_reflect normal_spec_reflect spec_reflect reflect normal_tnt normal_spec_tnt default_tnt normal_diffspec normal_diffspec_tnt normal_um normal_spec_um default_um trees trees_lod trees_normal grass
terrain_cb_w_4lyr terrain_cb_w_4lyr_lod terrain_cb_4lyr parallax normal_detail normal_spec_detail spec_detail normal_spec_detail_dpm normal_decal_tnt decal_spec_only mirror_default vehicle_paint1 default_detail
normal_decal_pxm normal_spec_decal_detail normal_spec_dpm normal_spec_pxm normal_pxm normal_spec_reflect_decal normal_decal_tnt_pxm cable cloth_default ped water_riverfoam emissive_tnt emissive_speclum
normal_spec_reflect_emissivenight spec_twiddle_tnt normal_spec_emissive gta_default gta_normal gta_spec""".split()
NOMES = {joaat(s + '.sps'): s for s in SHADERS}
NOMES.update({joaat(s): s for s in SHADERS})
