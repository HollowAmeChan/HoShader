using UnityEditor;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldYvonneFormalImport
    {
        [MenuItem("HoShader/Endfield Viewer/Import Yvonne formal actor")]
        public static void ImportMenu() => ImportBatch();

        public static void ImportBatch() => CreateImporter().ImportBatch();

        [MenuItem("HoShader/Endfield Viewer/Refresh Yvonne materials")]
        public static void RefreshMaterials() => CreateImporter().ImportBatch(materialsOnly: true);

        static EndfieldFormalActorImporter CreateImporter() =>
            new EndfieldFormalActorImporter(
                "Yvonne", "伊冯 / Yvonne", "chr_0017_yvonne", 9040000568069456470L,
                14, 1.7f, "Textures", useYvonneAliases: true);
    }
}
