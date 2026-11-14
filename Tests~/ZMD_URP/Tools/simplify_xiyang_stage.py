"""Reduce the read-only stage export to portable shader/camera parameters.

No Blender dependency; run after export_xiyang_stage_blend.py. Outputs local-only
data containing original numeric parameters, never source blend/character assets.
"""
import json
import math
from pathlib import Path

root = Path(__file__).resolve().parents[1] / 'StageExport'
data = json.loads((root / 'stage-export.json').read_text(encoding='utf-8'))
audit = json.loads((root / 'source-audit.json').read_text(encoding='utf-8'))

def dot(a, b): return sum(x*y for x,y in zip(a,b))
def transpose(a): return [list(x) for x in zip(*a)]
def mv(a,v): return [dot(r,v) for r in a]
def mm(a,b): return [[dot(r,c) for c in transpose(b)] for r in a]
def scale(a,s): return [x*s for x in a]
def add(a,b): return [x+y for x,y in zip(a,b)]
def normalize(v): return scale(v,1/math.sqrt(dot(v,v)))
def convert(v): return [v[0],v[2],-v[1]]
def inverse(a):
    d=(a[0][0]*(a[1][1]*a[2][2]-a[1][2]*a[2][1])
       -a[0][1]*(a[1][0]*a[2][2]-a[1][2]*a[2][0])
       +a[0][2]*(a[1][0]*a[2][1]-a[1][1]*a[2][0]))
    return [[(a[1][1]*a[2][2]-a[1][2]*a[2][1])/d,(a[0][2]*a[2][1]-a[0][1]*a[2][2])/d,(a[0][1]*a[1][2]-a[0][2]*a[1][1])/d],
            [(a[1][2]*a[2][0]-a[1][0]*a[2][2])/d,(a[0][0]*a[2][2]-a[0][2]*a[2][0])/d,(a[0][2]*a[1][0]-a[0][0]*a[1][2])/d],
            [(a[1][0]*a[2][1]-a[1][1]*a[2][0])/d,(a[0][1]*a[2][0]-a[0][0]*a[2][1])/d,(a[0][0]*a[1][1]-a[0][1]*a[1][0])/d]]
def nodes(owner): return {n['name']:n for n in data['node_trees'][owner]['nodes']}
def inp(n,index): return n['inputs'][index]['default']
def ramp(n): return [{'position':e['position'],'value':e['color'][0]} for e in n['color_ramp']['elements']]

g=nodes('Material:材质.001')
b=nodes('Material:材质.002')
floor_shift=data['recommended_unity_stage_root_y']
source_dome=next(o for o in data['objects'] if o['exported']=='Endfield_UI_Backdrop')['matrix_world_blender']
rot=inp(b['映射'],2)
x,y,z=rot
rx=[[1,0,0],[0,math.cos(x),-math.sin(x)],[0,math.sin(x),math.cos(x)]]
ry=[[math.cos(y),0,math.sin(y)],[0,1,0],[-math.sin(y),0,math.cos(y)]]
rz=[[math.cos(z),-math.sin(z),0],[math.sin(z),math.cos(z),0],[0,0,1]]
r=mm(rz,mm(ry,rx))
local_dir=mv(transpose(r),[1/3,1/3,1/3])
world_dir_b=mv(transpose(inverse([row[:3] for row in source_dome[:3]])),local_dir)
world_dir_u=convert(world_dir_b)
bias=dot(inp(b['映射'],1),[1/3,1/3,1/3])-dot(world_dir_b,[row[3] for row in source_dome[:3]])

source_light=data['lights'][0]
lm=source_light['matrix_world_blender']
toward_light_b=normalize([lm[i][2] for i in range(3)])
toward_light_u=convert(toward_light_b)
angular_offset=g['值.001']['outputs'][0]['default']
pi=g['值']['outputs'][0]['default']
source_angle=(math.atan2(-toward_light_b[0],-toward_light_b[1])+2*pi)%(2*pi)+angular_offset

cameras=[]
for c in data['cameras']:
    m=c['matrix_world_blender']
    position=convert([m[i][3] for i in range(3)])
    position[1]+=floor_shift
    cameras.append(dict(name=c['name'],active_in_source=c['active'],
                        position_unity_floor_normalized=position,
                        forward_unity=convert([-m[i][2] for i in range(3)]),
                        up_unity=convert([m[i][1] for i in range(3)]),
                        vertical_fov_deg_source_portrait=c['source_render_vertical_fov_deg'],
                        horizontal_fov_deg_source_portrait=c['source_render_horizontal_fov_deg'],
                        lens_mm=c['lens_mm'],source_aspect=2880/5120,
                        note='Use Quaternion.LookRotation(forward,up). Same vertical FOV in a landscape preview shows more horizontal scenery. Cameras other than the active close portrait were retained experiments; adapt framing to the female model bounds.'))

summary=dict(
    schema='zmd-xiyang-stage-simplified-v1',author='新杨XIYAG',
    provenance='Derived from the supplied local Blender stage node graph. Credit required; sale prohibited by the supplied RM notice. Keep assets out of UPM/Git.',
    export_manifest='stage-export.json',source_sha256=data['source_sha256'],
    source_unchanged=True,
    coordinate_system=dict(blender_to_unity='(x,y,z) -> (x,z,-y)',
                           ground_height_blender_z=data['ground_world_height_blender_z'],
                           floor_normalization_y=floor_shift,
                           source_character_root_blender=[0,0,-0.350210726261139],
                           note='This is a pure rotation, not a character scale change. Keep original FBX matrices; translate exported stage up by floor_normalization_y. Confirm imported floor bounds first. Source portrait character is not the female Endministrator and is excluded.'),
    ground=dict(object='Endfield_UI_Ground',shader_model='unlit emission with main-light shadow visibility',
                albedo_pattern=dict(texture='Textures/GroundPattern.png',source_colorspace='Non-Color',
                                    texture_mapping='uv*scale+offset, repeat',scale=inp(g['映射'],3),offset=inp(g['映射'],1),
                                    threshold_ramp=ramp(g['颜色渐变']),
                                    mix_low=inp(g['混合'],6)[:3],mix_high=inp(g['混合'],7)[:3]),
                radial=dict(expression='length(uv-float2(0.5,0.5))',ramp=ramp(g['颜色渐变.001'])),
                shadow=dict(source='Goo Shader Info Cast Shadows; replace with URP main-light realtimeShadow * bakedShadow as appropriate',
                            visibility_ramp=ramp(g['颜色渐变.002']),multiply_factor=inp(g['混合.002'],0),
                            directional_mask='smoothstep(0.5,0.5500000119,(uv.x-0.5)*cos(angle)-(uv.y-0.5)*sin(angle)+0.5)',
                            angle_exact='atan2((-L).x,(-L).y) normalized to [0,2*source_pi), then add source_angle_offset; L is Blender-world direction toward sun',
                            source_pi=pi,source_angle_offset=angular_offset,source_angle_radians=source_angle,
                            equivalent_unity_angle='atan2(towardLightUnity.x,-towardLightUnity.z)+0.6999998092651367, modulo 2*pi',
                            final_mask='max(visibility_ramp(mainLightShadow),directional_mask)'),
                output=dict(emission_strength=inp(g['自发光'],1),vector_scale=inp(g['Vector Math.023'],3),
                            combined_scale=inp(g['自发光'],1)*inp(g['Vector Math.023'],3),
                            expression='lerp(patternLow,patternHigh,patternRamp(texture(uv*2+float2(4.7,0)))) * radialRamp(length(uv-0.5)) * lerp(1,max(shadowRamp(visibility),directionalMask),0.625) * 0.84'),
                no_additional_mesh='Circular and zigzag details are in GroundPattern.png. Do not replace with arbitrary concentric meshes.'),
    backdrop=dict(object='Endfield_UI_Backdrop',shader_model='unlit emission, double sided / inward visible',
                  source_coordinates='Texture Coordinate Object -> Mapping POINT -> ColorRamp',
                  source_mapping=dict(location=inp(b['映射'],1),rotation_euler_xyz_radians=rot,scale=inp(b['映射'],3)),
                  vector_to_scalar='arithmetic mean of XYZ after POINT mapping',ramp=ramp(b['颜色渐变']),
                  emission_strength=inp(b['自发光'],1),vector_scale=inp(b['矢量运算'],3),
                  combined_scale=inp(b['自发光'],1)*inp(b['矢量运算'],3),
                  source_local_gradient_direction=local_dir,
                  unity_world_gradient_direction=world_dir_u,
                  unity_world_gradient_bias_before_stage_translation=bias,
                  unity_world_gradient_bias_floor_normalized=bias-world_dir_u[1]*floor_shift,
                  scalar_expression='dot(positionWS,unity_world_gradient_direction)+unity_world_gradient_bias_floor_normalized',
                  output_expression='linearRamp(scalar_expression) * combined_scale',
                  note='World-space gradient avoids FBX local-axis ambiguity. Only valid at original exported scale/orientation; for moved/rotated stage evaluate position in the unmodified stage basis.'),
    lighting=dict(main_light=dict(type='Directional',color_linear=source_light['color'],intensity=source_light['energy'],
                                  use_color_temperature=False,toward_light_unity=toward_light_u,
                                  transform_forward_unity=scale(toward_light_u,-1),
                                  transform_up_unity=convert([lm[i][1] for i in range(3)])),
                  fill_lights=[],
                  dry_environment=dict(texture='Textures/EndfieldEnvironment003.png',colorspace='sRGB',
                                       rotation_blender_z_radians=0.5078908205032349,
                                       hue=0.5,saturation=0.8999999761581421,value=1.1999998092651367,
                                       strength=1.0999999046325684,
                                       use='non-camera rays: ambient/reflection',
                                       note='Image is LDR packed PNG; source original environment sampling, not a generic studio softbox.'),
                  camera_world_color_linear=[0.6569281816482544]*3,
                  rain_environment=dict(enabled=False,texture='Textures/EndfieldReflectionDefault4.png',hue=0.5,saturation=0.5999999046325684,value=2,strength=1.4000002145767212),
                  unused_environment='Textures/EndfieldReflectionDefault0.png is present but disconnected'),
    color_management=data['view'],display=data['display'],
    source_render=dict(width=2880,height=5120,aspect=0.5625,frame_rate=25),
    cameras=cameras,
    conversion_limits=['Goo Shader Info is unavailable in stock Blender/URP. Ground shadow visibility uses native URP shadows.',
                       'AgX Medium High Contrast and Blender AUTO curve handles do not equal Unity Neutral. Preserve source values for calibration rather than claim an exact output transform.',
                       'No original character, rig, camera, lights, rain implementation, or source blend is copied into the FBX.',
                       'The small source ground seam and dome floor relation are preserved; normalize the ground from imported bounds before placing the female model.'])
(root/'stage-simplified.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'output':str(root/'stage-simplified.json'),'gradientDirection':world_dir_u,
                  'gradientBias':summary['backdrop']['unity_world_gradient_bias_floor_normalized'],
                  'sourceGroundAngle':source_angle,'sourceMainLightToward':toward_light_u},ensure_ascii=False))
