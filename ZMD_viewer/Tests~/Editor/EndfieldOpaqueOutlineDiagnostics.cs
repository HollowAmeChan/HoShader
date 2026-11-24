using System.Linq;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP.Universal;
using UnityEngine;
public static class EndfieldOpaqueOutlineDiagnostics
{
    public static object Inspect()
    {
        var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
        var entry=viewer.characters.Single(x=>x?.definition?.characterId=="chr_0025_ardelia");
        var camera=entry.controls.previewCamera;var normal=camera.GetComponent<EndfieldNativePreGB>();
        var shadow=camera.GetComponent<EndfieldCharacterShadow>();var overlay=camera.GetComponent<EndfieldCharacterOverlay>();
        return new {camera=camera.GetInstanceID(),normalStatus=normal.LastStatus,normalDraws=normal.LastExecutedDrawCount,
            normalFrame=normal.LastExecutedFrame,frame=Time.frameCount,normalSubject=normal.subject?.name,
            shadowStatus=shadow.LastStatus,shadowRole=shadow.enableRoleShadows,shadowSpot=shadow.enablePunctualShadows,shadowSubject=shadow.subject?.name,
            overlaySubject=overlay?.subject?.name,features=Resources.FindObjectsOfTypeAll<EndfieldCharacterShadowRendererFeature>()
                .Select(x=>new {x.name,x.LastStatus,x.LastExecutedCameraInstanceId,x.LastOutlineInputStatus}).ToArray()};
    }
}
