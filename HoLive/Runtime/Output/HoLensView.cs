using System;
using System.Reflection;
using HoUrpExtension.VolumeLight;
using UnityEngine;

namespace HoLive
{
    // HoUrpExtension builds before and after light optics share the same package version.
    // Resolve the optional API once. Only the bound delegates run during sampling.
    internal sealed class HoLensView : IDisposable
    {
        const string TypeName = "HoUrpExtension.VolumeLight.HoLightOptics";
        static readonly Type ViewType = typeof(HoVolumeLightSource).Assembly.GetType(TypeName);
        static readonly ConstructorInfo Constructor = ViewType?.GetConstructor(new[] { typeof(Camera) });
        static readonly MethodInfo StartFrame = ViewType?.GetMethod("Begin",
            new[] { typeof(float), typeof(bool), typeof(float), typeof(float) });
        static readonly MethodInfo Submit = ViewType?.GetMethod("AddGlare",
            new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(Color), typeof(float), typeof(float) });
        static readonly MethodInfo CanGlow = ViewType?.GetProperty("SupportsGlow")?.GetGetMethod();
        static readonly MethodInfo Reset = ViewType?.GetMethod("Clear", Type.EmptyTypes);

        internal static readonly bool Supported = Constructor != null && StartFrame != null && Submit != null &&
            CanGlow != null && Reset != null && typeof(IDisposable).IsAssignableFrom(ViewType);

        readonly IDisposable instance;
        internal readonly Action<float, bool, float, float> Begin;
        internal readonly Func<Vector3, Vector3, float, Color, float, float, bool> Add;
        internal readonly Func<bool> SupportsGlow;
        internal readonly Action Clear;

        internal HoLensView(Camera camera)
        {
            instance = (IDisposable)Constructor.Invoke(new object[] { camera });
            try
            {
                Begin = Bind<Action<float, bool, float, float>>(StartFrame);
                Add = Bind<Func<Vector3, Vector3, float, Color, float, float, bool>>(Submit);
                SupportsGlow = Bind<Func<bool>>(CanGlow);
                Clear = Bind<Action>(Reset);
            }
            catch
            {
                instance.Dispose();
                throw;
            }
        }

        T Bind<T>(MethodInfo method) where T : Delegate => (T)method.CreateDelegate(typeof(T), instance);

        public void Dispose() => instance.Dispose();
    }
}
