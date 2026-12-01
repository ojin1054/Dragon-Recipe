using UnityEditor.AssetImporters;

namespace DragonRecipe.EditorTools
{
    // Environment sculpts share the indexed palette/triangle format with wildlife.
    [ScriptedImporter(1, "landform")]
    public class LandscapeImporter : FaunaImporter { }
}
