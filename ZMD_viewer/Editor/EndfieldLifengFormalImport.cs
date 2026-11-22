using UnityEditor;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldLifengFormalImport
    {
        const string CharacterId = "chr_0015_lifeng";

        [MenuItem("HoShader/Endfield Viewer/Import Lifeng formal actor")]
        public static void ImportBatch() => new EndfieldFormalActorImporter(
            "Lifeng", "\u9ECE\u98CE / Lifeng", CharacterId, 1352880689557939516L,
            12, 1.7f, "SourceTextures").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Lifeng material preview")]
        public static void RegisterBatch() => EndfieldMaterialPreviewSceneSetup.Setup(
            CharacterId, "Lifeng", "Assets/EndfieldLocal/Lifeng/LifengFormal.prefab",
            "Assets/EndfieldPreview/Viewer/Lifeng.asset", "TestResults/LifengIntegration/scene-setup.json");
    }
}
