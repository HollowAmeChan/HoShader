#ifndef HO_POST_CLOCK_INCLUDED
#define HO_POST_CLOCK_INCLUDED

// Local to the draw. A missing binding must not affect Scene View or other cameras.
float4 _HoPostClock;
float HoPostSeconds() { return _HoPostClock.w > 0 ? _HoPostClock.x : _Time.y; }
float HoPostFrame24() { return _HoPostClock.w > 0 ? _HoPostClock.y : floor(_Time.y * 24.0); }
float HoPostFrame30() { return _HoPostClock.w > 0 ? _HoPostClock.z : floor(_Time.y * 30.0); }
float HoPostFrame60() { return _HoPostClock.w > 0 ? _HoPostClock.w - 1 : floor(_Time.y * 60.0); }

#endif
