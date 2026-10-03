from pathlib import Path
from functools import lru_cache
import struct,zlib
ROOT=Path(__file__).resolve().parents[1]/'Runtime'/'Luts'
W,H=256,64
# Artist-authored sRGB stops: shadow -> light, with cool and warm rows in each family.
PALETTES={
'Natural':(
 [(0,(.37,.33,.46)),(.22,(.49,.43,.57)),(.48,(.67,.60,.71)),(.76,(.82,.80,.85)),(1,(.91,.94,.98))],
 [(0,(.46,.29,.33)),(.22,(.61,.38,.37)),(.48,(.78,.56,.47)),(.76,(.93,.78,.66)),(1,(.99,.94,.86))]),
'Soft':(
 [(0,(.48,.43,.54)),(.22,(.60,.54,.66)),(.48,(.75,.69,.78)),(.76,(.86,.85,.90)),(1,(.94,.96,.99))],
 [(0,(.57,.39,.40)),(.22,(.70,.49,.45)),(.48,(.84,.65,.55)),(.76,(.96,.84,.73)),(1,(.99,.96,.90))]),
'Stylized':(
 [(0,(.32,.30,.47)),(.22,(.46,.38,.61)),(.48,(.67,.52,.74)),(.76,(.81,.76,.88)),(1,(.90,.94,.99))],
 [(0,(.44,.23,.32)),(.22,(.63,.31,.37)),(.48,(.85,.49,.43)),(.76,(.99,.73,.57)),(1,(.99,.92,.81))]),
# Subtle natural variants: muted shadow tints and low-chroma transitions/highlights.
'Rose':(
 [(0,(.445,.410,.450)),(.22,(.565,.525,.565)),(.48,(.730,.690,.720)),(.76,(.875,.850,.865)),(1,(.960,.950,.960))],
 [(0,(.475,.415,.405)),(.22,(.600,.525,.515)),(.48,(.765,.690,.670)),(.76,(.910,.855,.830)),(1,(.975,.950,.935))]),
'Golden':(
 [(0,(.430,.425,.430)),(.22,(.550,.545,.545)),(.48,(.715,.710,.695)),(.76,(.865,.860,.835)),(1,(.955,.955,.940))],
 [(0,(.465,.435,.400)),(.22,(.585,.550,.505)),(.48,(.750,.715,.660)),(.76,(.900,.875,.815)),(1,(.975,.960,.915))]),
'Pearl':(
 [(0,(.425,.425,.455)),(.22,(.540,.545,.580)),(.48,(.700,.710,.740)),(.76,(.850,.865,.890)),(1,(.950,.965,.975))],
 [(0,(.450,.425,.430)),(.22,(.575,.540,.550)),(.48,(.735,.700,.710)),(.76,(.890,.855,.865)),(1,(.975,.955,.950))]),
'Beige':(
 [(0,(.435,.420,.425)),(.22,(.555,.540,.540)),(.48,(.720,.705,.695)),(.76,(.870,.860,.845)),(1,(.960,.955,.945))],
 [(0,(.465,.425,.405)),(.22,(.590,.540,.510)),(.48,(.750,.700,.660)),(.76,(.900,.865,.825)),(1,(.975,.955,.925))]),
'Sage':(
 [(0,(.415,.430,.435)),(.22,(.530,.550,.550)),(.48,(.695,.715,.705)),(.76,(.850,.870,.855)),(1,(.945,.965,.950))],
 [(0,(.445,.435,.400)),(.22,(.570,.550,.505)),(.48,(.740,.715,.665)),(.76,(.890,.875,.820)),(1,(.970,.960,.920))]),
'Mauve':(
 [(0,(.435,.410,.455)),(.22,(.550,.525,.580)),(.48,(.715,.685,.735)),(.76,(.865,.845,.890)),(1,(.955,.945,.970))],
 [(0,(.465,.415,.430)),(.22,(.590,.525,.550)),(.48,(.750,.685,.705)),(.76,(.905,.850,.865)),(1,(.975,.950,.955))])}
def endpoint_slope(h0, h1, d0, d1):
 slope = ((2*h0+h1)*d0-h0*d1)/(h0+h1)
 if slope*d0 <= 0:
  return 0.0
 if d0*d1 <= 0 and abs(slope) > 3*abs(d0):
  return 3*d0
 return slope

@lru_cache(maxsize=None)
def color_slopes(stops):
 """Shape-preserving cubic tangents. Internal color stops need not flatten out."""
 h = [b[0]-a[0] for a,b in zip(stops,stops[1:])]
 channels = []
 for channel in range(3):
  d = [(b[1][channel]-a[1][channel])/width for a,b,width in zip(stops,stops[1:],h)]
  if len(d) == 1:
   channels.append((d[0],d[0]))
   continue
  slopes = [endpoint_slope(h[0],h[1],d[0],d[1])]
  for i in range(1,len(stops)-1):
   if d[i-1]*d[i] <= 0:
    slopes.append(0.0)
   else:
    w1,w2 = 2*h[i]+h[i-1],h[i]+2*h[i-1]
    slopes.append((w1+w2)/(w1/d[i-1]+w2/d[i]))
  slopes.append(endpoint_slope(h[-1],h[-2],d[-1],d[-2]))
  channels.append(tuple(slopes))
 return tuple(channels)

def row_color(stops,x):
 stops = tuple(stops)
 slopes = color_slopes(stops)
 for i,((a,ca),(b,cb)) in enumerate(zip(stops,stops[1:])):
  if x <= b:
   t = max(0,min(1,(x-a)/(b-a)))
   h00,h10 = 2*t**3-3*t*t+1,t**3-2*t*t+t
   h01,h11 = -2*t**3+3*t*t,t**3-t*t
   return tuple(h00*u+h10*(b-a)*slopes[c][i]+h01*v+h11*(b-a)*slopes[c][i+1] for c,(u,v) in enumerate(zip(ca,cb)))
 return stops[-1][1]
def chunk(t,data):return struct.pack('>I',len(data))+t+data+struct.pack('>I',zlib.crc32(t+data)&0xffffffff)
def write_palette(name, cool, warm):
 raw=bytearray()
 for py in range(H):
  # PNG top = warm, Unity v=0 bottom = cool.
  y=1-py/(H-1);raw.append(0)
  for px in range(W):
   x=px/(W-1);a=row_color(cool,x);b=row_color(warm,x)
   # RGB16 preserves subtle gradients; increasing width alone cannot recover RGB8 precision.
   raw.extend(struct.pack('>HHH',*(round((u+(v-u)*y)*65535) for u,v in zip(a,b))))
 png=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',W,H,16,2,0,0,0))+chunk(b'sRGB',b'\x00')+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b'')
 path=ROOT/f'SkinShadow_{name}.png';path.write_bytes(png);print(path.name,len(png))

if __name__ == '__main__':
 for name,(cool,warm) in PALETTES.items():
  write_palette(name,cool,warm)
