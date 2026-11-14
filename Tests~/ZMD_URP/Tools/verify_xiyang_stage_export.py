"""Read-only verification of the two-mesh stage FBX and derived gradient math.

Run Blender --background --factory-startup --python this.py -- StageExport.
"""
import bpy
import hashlib
import json
import sys
from pathlib import Path
from mathutils import Euler, Matrix, Vector

folder=Path(sys.argv[sys.argv.index('--')+1])
report=json.loads((folder/'stage-export.json').read_text(encoding='utf-8'))
simple=json.loads((folder/'stage-simplified.json').read_text(encoding='utf-8'))
assert hashlib.sha256(Path(report['source']).read_bytes()).hexdigest()==report['source_sha256']
assert hashlib.sha256((folder/report['fbx']).read_bytes()).hexdigest()==report['fbx_sha256']
for image in report['images']:
    assert not image.get('missing'),image
    assert hashlib.sha256((folder/image['path']).read_bytes()).hexdigest()==image['sha256']

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(folder/report['fbx']))
objects=list(bpy.data.objects)
assert len(objects)==2,[(o.name,o.type) for o in objects]
assert {o.name for o in objects}=={'Endfield_UI_Ground','Endfield_UI_Backdrop'}
assert all(o.type=='MESH' for o in objects)
summaries=[]
for o in objects:
    bound=[o.matrix_world@Vector(c) for c in o.bound_box]
    summaries.append(dict(name=o.name,vertices=len(o.data.vertices),polygons=len(o.data.polygons),
                          uv_layers=[u.name for u in o.data.uv_layers],
                          bounds_blender_min=[min(v[k] for v in bound) for k in range(3)],
                          bounds_blender_max=[max(v[k] for v in bound) for k in range(3)]))
ground=next(x for x in summaries if x['name']=='Endfield_UI_Ground')
assert abs(ground['bounds_blender_min'][2]-report['ground_world_height_blender_z'])<1e-5
assert ground['uv_layers'],'Source ground UVs missing'

dome=simple['backdrop']
source=next(o for o in report['objects'] if o['exported']=='Endfield_UI_Backdrop')
inverse=Matrix(source['matrix_world_blender']).inverted()
rotation=Euler(dome['source_mapping']['rotation_euler_xyz_radians'],'XYZ').to_matrix()
location=Vector(dome['source_mapping']['location'])
direction=Vector(dome['unity_world_gradient_direction'])
parity=[]
for p in [(0,0,0),(.1,-1,1.7),(5,5,10),(-12,24,-1)]:
    p=Vector(p)
    mapped=rotation@(inverse@p)+location
    original=sum(mapped)/3
    unity=Vector((p.x,p.z+simple['coordinate_system']['floor_normalization_y'],-p.y))
    reduced=direction.dot(unity)+dome['unity_world_gradient_bias_floor_normalized']
    error=abs(original-reduced)
    assert error<1e-6,(p,original,reduced,error)
    parity.append(dict(source_world=list(p),original=original,reduced=reduced,error=error))
result=dict(schema='zmd-xiyang-stage-verification-v1',source_sha256_unchanged=True,
            fbx_sha256_matches=True,all_4_textures_sha256_match=True,
            exported_objects=summaries,gradient_math_samples=parity,
            limits='This verifies mesh/UV/provenance and reduced gradient math, not Goo rendering equivalence or Unity import.')
(folder/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print('STAGE_VERIFICATION',json.dumps(result,ensure_ascii=False))
