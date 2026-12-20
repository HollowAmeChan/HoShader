using System;
using System.Collections.Generic;
using UnityEngine;
using HoLive.Fixtures;
using HoLive.Audience;

namespace HoLive.Control
{
    [Serializable]
    public sealed class HoGroup
    {
        public string id;
        public Transform follow;
        public HoFixture[] fixtures = Array.Empty<HoFixture>();
        public HoAudienceSection[] audience = Array.Empty<HoAudienceSection>();
    }

    /// <summary>Deterministic fixture and crowd playback. With autoPlay off, sample by frame, seconds or an external clock.</summary>
    [DisallowMultipleComponent, AddComponentMenu("HoLive/Performance Rig")]
    public sealed class HoLiveRig : MonoBehaviour
    {
        public Transform stageSpace;
        public HoFixtureLibrary library;
        public HoGroup[] groups = Array.Empty<HoGroup>();
        public TextAsset cues;
        public bool autoPlay;
        [Min(0)] public float playFrom;
        public HoCueSheet Sheet {get; private set;}
        public double Seconds {get; private set;}
        HoGroup[] bindings;
        Transform addressRoot;
        HashSet<Component> boundTargets;
        bool[] goboMissing;

        /// <summary>True only for devices in the current sheet, including disabled devices.</summary>
        public bool Controls(Component device) => device && boundTargets != null && boundTargets.Contains(device);

        void OnEnable()
        {
            if (cues) Load(cues.text);
            if (autoPlay && Sheet != null) Sample(playFrom);
        }

        void LateUpdate()
        {
            if (autoPlay && Sheet != null) Sample(Seconds+Time.deltaTime);
        }

        public void Load(string json) => Bind(HoCueSheet.Parse(json));

        /// <summary>
        /// Resolve ordered addresses once under root. Unlisted devices remain available to the venue.
        /// Neither the serialized groups nor stageSpace are changed.
        /// </summary>
        public void LoadByAddress(string json, Transform root, Transform follow = null)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            var sheet = HoCueSheet.Parse(json);
            var lights = Index(root.GetComponentsInChildren<HoFixture>(true), x => x.address);
            var sections = Index(root.GetComponentsInChildren<HoAudienceSection>(true), x => x.address);
            var resolved = new HoGroup[sheet.channels.Length];
            for (int i = 0; i < resolved.Length; ++i)
            {
                var channel = sheet.channels[i];
                if (!channel.Addressed)
                    throw new InvalidOperationException("No addresses for " + channel.group);
                resolved[i] = new HoGroup {
                    id = channel.group, follow = follow,
                    fixtures = Resolve(channel.group, channel.fixtures, lights),
                    audience = Resolve(channel.group, channel.audience, sections)
                };
            }
            BindTo(sheet, resolved, root);
        }

        static Dictionary<string,T> Index<T>(T[] devices, Func<T,string> getAddress) where T : Component
        {
            var index = new Dictionary<string,T>(StringComparer.Ordinal);
            foreach (var device in devices)
            {
                string address = getAddress(device);
                if (string.IsNullOrWhiteSpace(address)) continue;
                // Ambiguous addresses fail only if this sheet asks for them.
                if (!index.TryAdd(address, device)) index[address] = null;
            }
            return index;
        }

        static T[] Resolve<T>(string group, string[] addresses, Dictionary<string,T> index) where T : Component
        {
            if (addresses == null || addresses.Length == 0) return Array.Empty<T>();
            var devices = new T[addresses.Length];
            for (int i = 0; i < devices.Length; ++i)
            {
                string address = addresses[i];
                if (string.IsNullOrWhiteSpace(address) || !index.TryGetValue(address, out var device) || !device)
                    throw new InvalidOperationException($"Unknown or ambiguous {typeof(T).Name} '{address}' in {group}.");
                devices[i] = device;
            }
            return devices;
        }

        Texture2D Gobo(int index)
        {
            if (index < 0 || !library) return null;
            var textures = library.gobos;
            return textures != null && index < textures.Length ? textures[index] : null;
        }

        /// <summary>A bad sheet leaves the previous bindings untouched.</summary>
        public void Bind(HoCueSheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            sheet.Validate();
            foreach (var channel in sheet.channels)
                if (channel.Addressed) throw new InvalidOperationException("Use LoadByAddress for " + channel.group);
            BindTo(sheet, groups, null);
        }

        void BindTo(HoCueSheet sheet, HoGroup[] proposed, Transform root)
        {
            if (proposed == null || proposed.Length == 0)
                throw new InvalidOperationException("No groups assigned to this HoLive rig.");
            var map = new Dictionary<string,HoGroup>(StringComparer.Ordinal);
            var targets = new HashSet<Component>();
            foreach (var g in proposed)
                if (g == null || string.IsNullOrWhiteSpace(g.id) || !map.TryAdd(g.id,g))
                    throw new InvalidOperationException("Missing or duplicate group id.");
            var next = new HoGroup[sheet.channels.Length];
            for (int j=0;j<next.Length;++j)
            {
                var channel=sheet.channels[j];
                if (!map.TryGetValue(channel.group,out var group))
                    throw new InvalidOperationException("No bound group named "+channel.group);
                if (group.fixtures==null || group.audience==null || group.fixtures.Length+group.audience.Length==0)
                    throw new InvalidOperationException("Empty group "+channel.group);
                foreach(var fixture in group.fixtures)
                    if(!fixture || !targets.Add(fixture)) throw new InvalidOperationException("Missing or duplicate fixture in "+channel.group);
                foreach(var zone in group.audience)
                    if(!zone || !targets.Add(zone)) throw new InvalidOperationException("Missing or duplicate section in "+channel.group);
                foreach (var cue in channel.keys)
                {
                    if (cue.aimType==HoAim.Follow && !group.follow && group.fixtures.Length>0)
                        throw new InvalidOperationException("Follow transform missing for "+channel.group);
                    if (cue.gobo>=0 && !Gobo(cue.gobo))
                        throw new InvalidOperationException("Gobo missing for "+channel.group);
                }
                next[j]=group;
            }
            boundTargets=targets;
            addressRoot=root;
            bindings=next;
            goboMissing=new bool[next.Length];
            Sheet=sheet;
        }

        public void SetFrame(int frame)
        {
            if (Sheet == null) throw new InvalidOperationException("Bind a cue sheet before sampling.");
            Sample(Math.Max(0,frame)/(double)Sheet.fps);
        }

        public void Sample(double seconds)
        {
            if (Sheet == null) throw new InvalidOperationException("Bind a cue sheet before sampling.");
            var clock=new HoLiveTime(Math.Max(0,seconds),Sheet.bpm,Sheet.beatZero,Sheet.fps);
            Seconds=clock.Seconds;
            Transform basis=addressRoot?addressRoot:stageSpace?stageSpace:transform;
            for (int j=0;j<bindings.Length;++j)
            {
                var group=bindings[j];
                var channel=Sheet.channels[j];
                channel.Span(clock.Seconds*Sheet.fps,out var a,out var b,out float blend);
                // A venue can replace or unload its library after a successful binding.
                // Resolve once per channel so an unavailable pattern only mutes that bank.
                var cookie=Gobo(b.gobo);
                bool missing=b.gobo>=0 && !cookie;
                if(missing && !goboMissing[j])
                    Debug.LogWarning($"HoLive muted fixtures in {group.id}: Gobo {b.gobo} is unavailable.",this);
                goboMissing[j]=missing;
                bool needsFollow=a.aimType==HoAim.Follow || b.aimType==HoAim.Follow;
                for (int i=0;i<group.fixtures.Length;++i)
                {
                    var fixture=group.fixtures[i];
                    if(!fixture || !fixture.gameObject.activeInHierarchy) continue;
                    if (!fixture.enabled || missing || (needsFollow && !group.follow))
                    { fixture.Blackout(); continue; }
                    float pos=group.fixtures.Length==1 ? .5f : i/(group.fixtures.Length-1f);
                    float across=pos*2-1;
                    Vector3 target=Vector3.Lerp(a.Target(clock,basis,group.follow,across,pos),
                        b.Target(clock,basis,group.follow,across,pos),blend);
                    fixture.AimAt(target);
                    float x=i/(float)group.fixtures.Length;
                    float gain=Mathf.Lerp(a.Gain(clock,x),b.Gain(clock,x),blend);
                    var state = new HoFixtureState
                    {
                        color=Color.Lerp(a.ColorAt(pos),b.ColorAt(pos),blend),
                        lightPower=gain*Mathf.Lerp(a.surface,b.surface,blend),
                        beamPower=Mathf.Lerp(a.air,b.air,blend),
                        lensPower=gain*Mathf.Lerp(a.lens,b.lens,blend),
                        angle=Mathf.Lerp(a.angle,b.angle,blend),core=Mathf.Lerp(a.inner,b.inner,blend),
                        airAngle=Mathf.Lerp(a.airAngle<=0?a.angle:a.airAngle,b.airAngle<=0?b.angle:b.airAngle,blend),
                        stabilize=b.stabilize,cookie=cookie,
                        roll=Mathf.LerpAngle(a.Spin(clock),b.Spin(clock),blend)
                    };
                    if(a.airAngle<=0 && b.airAngle<=0) state.airAngle=0;
                    if(b.cellMix>0 && (b.cellMask!=-1||b.cellAlt!=0))
                    {
                        int count=fixture.CellCount;
                        double tick=clock.Beat*b.cellStep;
                        int step=(int)(Math.Sign(tick)*(Math.Floor(Math.Abs(tick)+1e-6)%count));
                        state.cells=new HoLensCells(b.cellMask,b.cellAlt,b.cellTint,b.cellMix).Shift(count,step);
                    }
                    fixture.Apply(state,clock);
                }
                if(group.audience.Length==0)continue;
                var audience=new HoAudienceState
                {
                    primary=Color.Lerp(a.tintA,b.tintA,blend),secondary=Color.Lerp(a.tintB,b.tintB,blend),
                    call=b.callType, intensity=Mathf.Lerp(a.audience*a.intensity,b.audience*b.intensity,blend),
                    motion=Mathf.Lerp(a.motion,b.motion,blend),sync=Mathf.Lerp(a.sync,b.sync,blend),
                    beatsPerCycle=b.period,phase=b.phase, pulse=Mathf.Lerp(a.pulse,b.pulse,blend),
                    horizontalWave=Mathf.Lerp(a.seatWave,b.seatWave,blend),
                    rowWave=Mathf.Lerp(a.rowWave,b.rowWave,blend),
                    secondaryFraction=Mathf.Lerp(a.alternate,b.alternate,blend)
                };
                for(int i=0;i<group.audience.Length;i++)
                {
                    var zone=group.audience[i];
                    if (!zone)continue;
                    audience.phase=b.phase+b.stagger*i/Mathf.Max(1,group.audience.Length-1);
                    zone.Apply(audience,clock);
                }
            }
        }
    }
}
