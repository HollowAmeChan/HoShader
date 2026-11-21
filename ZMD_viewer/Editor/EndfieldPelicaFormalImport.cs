using UnityEditor;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldPelicaFormalImport
    {
        const string CharacterId = "chr_0004_pelica";

        [MenuItem("HoShader/Endfield Viewer/Import Perlica formal actor")]
        public static void ImportBatch() => new EndfieldFormalActorImporter(
            "Pelica", "\u4F69\u4E3D\u5361 / Perlica", CharacterId, -6727969293054765245L,
            13, 1.7f, "SourceTextures").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Perlica material preview")]
        public static void RegisterBatch() => EndfieldMaterialPreviewSceneSetup.Setup(
            CharacterId, "Pelica", "Assets/EndfieldLocal/Pelica/PelicaFormal.prefab",
            "Assets/EndfieldPreview/Viewer/Pelica.asset", "TestResults/PelicaIntegration/scene-setup.json");
    }
}
