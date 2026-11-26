using UnityEditor;
using UnityEngine;
using HoShader.FurURP;

namespace HoShader.FurURP.Editor
{
    public static class FuzzBoundsTools
    {
        [MenuItem("Tools/HoShader/Fur/Pad Bounds on Selected Objects")]
        public static void PadSelected()
        {
            foreach (GameObject selected in Selection.gameObjects)
                foreach (Renderer renderer in selected.GetComponentsInChildren<Renderer>(true))
                    if (!renderer.GetComponent<FuzzBounds>()) Undo.AddComponent<FuzzBounds>(renderer.gameObject);
        }
    }
}
