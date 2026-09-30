from pathlib import Path
import struct,zlib
ROOT=Path(__file__).resolve().parents[1]/'Runtime'/'Luts'
W,H=256,64
# Artist-authored sRGB stops: shadow -> light; cool and warm rows share the same tonal distribution.
PALETTES={
'Natural':(
 [(0,(.37,.33,.46)),(.22,(.49,.43,.57)),(.48,(.67,.60,.71)),(.76,(.82,.80,.85)),(1,(.91,.94,.98))],
 [(0,(.46,.29,.33)),(.22,(.61,.38,.37)),(.48,(.78,.56,.47)),(.76,(.93,.78,.66)),(1,(.99,.94,.86))]),
'Soft':(
 [(0,(.48,.43,.54)),(.22,(.60,.54,.66)),(.48,(.75,.69,.78)),(.76,(.86,.85,.90)),(1,(.94,.96,.99))],
 [(0,(.57,.39,.40)),(.22,(.70,.49,.45)),(.48,(.84,.65,.55)),(.76,(.96,.84,.73)),(1,(.99,.96,.90))]),
'Stylized':(
 [(0,(.32,.30,.47)),(.22,(.46,.38,.61)),(.48,(.67,.52,.74)),(.76,(.81,.76,.88)),(1,(.90,.94,.99))],
 [(0,(.44,.23,.32)),(.22,(.63,.31,.37)),(.48,(.85,.49,.43)),(.76,(.99,.73,.57)),(1,(.99,.92,.81))])}
def row_color(stops,x):
 for (a,ca),(b,cb) in zip(stops,stops[1:]):
  if x<=b:
   t=max(0,min(1,(x-a)/(b-a)));t=t*t*(3-2*t)
   return tuple(u+(v-u)*t for u,v in zip(ca,cb))
 return stops[-1][1]
def chunk(t,data):return struct.pack('>I',len(data))+t+data+struct.pack('>I',zlib.crc32(t+data)&0xffffffff)
for name,(cool,warm) in PALETTES.items():
 raw=bytearray()
 for py in range(H):
  # PNG top = warm, Unity v=0 bottom = cool.
  y=1-py/(H-1);raw.append(0)
  for px in range(W):
   x=px/(W-1);a=row_color(cool,x);b=row_color(warm,x)
   raw.extend(round((u+(v-u)*y)*255) for u,v in zip(a,b))
 png=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',W,H,8,2,0,0,0))+chunk(b'sRGB',b'\x00')+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b'')
 path=ROOT/f'SkinShadow_{name}.png';path.write_bytes(png);print(path.name,len(png))
