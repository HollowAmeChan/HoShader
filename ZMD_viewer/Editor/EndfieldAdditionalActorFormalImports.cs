using UnityEditor;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldAdditionalActorFormalImports
    {
        [MenuItem("HoShader/Endfield Viewer/Import Ardelia formal actor")]
        public static void ImportArdelia() => ArdeliaImporter().ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Refresh Ardelia materials")]
        public static void RefreshArdeliaMaterials() => ArdeliaImporter().ImportBatch(materialsOnly: true);

        public static void RefreshArdeliaMaterialsWithoutExit() => ArdeliaImporter().ImportWithoutExit(materialsOnly: true);

        static EndfieldFormalActorImporter ArdeliaImporter() => new EndfieldFormalActorImporter(
            "Ardelia", "\u827E\u5C14\u9EDB\u62C9 / Ardelia", "chr_0025_ardelia", -9154211406247000246L,
            18, 1.7f, "SourceTextures");

        [MenuItem("HoShader/Endfield Viewer/Register Ardelia material preview")]
        public static void RegisterArdelia() => Register("chr_0025_ardelia", "Ardelia", "Ardelia");

        [MenuItem("HoShader/Endfield Viewer/Import Gilberta formal actor")]
        public static void ImportGilberta() => new EndfieldFormalActorImporter(
            "Aglina", "\u6D01\u5C14\u4F69\u5854 / Gilberta", "chr_0013_aglina", 8766523416076964802L,
            14, 1.7f, "SourceTextures").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Gilberta material preview")]
        public static void RegisterGilberta() => Register("chr_0013_aglina", "Aglina", "Gilberta");

        [MenuItem("HoShader/Endfield Viewer/Import Ember formal actor")]
        public static void ImportEmber() => new EndfieldFormalActorImporter(
            "Azrila", "\u4F59\u70EC / Ember", "chr_0009_azrila", 4184670875324146912L,
            14, 1.7f, "SourceTextures", workspaceIdOverride: "ember", motionToken: "azrila").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Ember material preview")]
        public static void RegisterEmber() => Register("chr_0009_azrila", "Azrila", "Ember");

        [MenuItem("HoShader/Endfield Viewer/Import Rossi formal actor")]
        public static void ImportRossi() => new EndfieldFormalActorImporter(
            "Wulfa", "\u6D1B\u832C / Rossi", "chr_0028_wulfa", 3219298152177537347L,
            16, 1.7f, "SourceTextures").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Rossi material preview")]
        public static void RegisterRossi() => Register("chr_0028_wulfa", "Wulfa", "Rossi");

        [MenuItem("HoShader/Endfield Viewer/Import Akekuri formal actor")]
        public static void ImportAkekuri() => AkekuriImporter().ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Refresh Akekuri materials")]
        public static void RefreshAkekuriMaterials() => AkekuriImporter().ImportBatch(materialsOnly: true);

        static EndfieldFormalActorImporter AkekuriImporter() => new EndfieldFormalActorImporter(
            "Akekuri", "\u79CB\u6817 / Akekuri", "chr_0019_karin", -4367567866694065985L,
            13, 1.7f, "SourceTextures", motionToken: "Karin");

        [MenuItem("HoShader/Endfield Viewer/Register Akekuri material preview")]
        public static void RegisterAkekuri() => Register("chr_0019_karin", "Akekuri", "Akekuri");

        [MenuItem("HoShader/Endfield Viewer/Import Jue formal actor")]
        public static void ImportJue() => new EndfieldFormalActorImporter(
            "Jue", "\u8BC0 / Jue", "chr_0032_lizhiyan", 5260910679671915083L,
            20, 1.7f, "SourceTextures", motionToken: "lizhiyan").ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Register Jue material preview")]
        public static void RegisterJue() => Register("chr_0032_lizhiyan", "Jue", "Jue");

        static void Register(string characterId, string assetName, string groupName) =>
            EndfieldMaterialPreviewSceneSetup.Setup(characterId, groupName,
                "Assets/EndfieldLocal/" + assetName + "/" + assetName + "Formal.prefab",
                "Assets/EndfieldPreview/Viewer/" + assetName + ".asset",
                "TestResults/" + assetName + "Integration/scene-setup.json");
    }
}
