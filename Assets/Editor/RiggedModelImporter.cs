using UnityEditor;

namespace CrittersOfCalamity.EditorTools
{
    /// <summary>
    /// The rigged unit miniatures (Assets/Resources/Models/Rigged, made by Tools/Blender/rig_units.py) import with
    /// Legacy animation so the board can play their clips by name (Idle, Walk, Attack, Work, Hit, Cheer), and with the
    /// axis conversion baked in so the model's root has no rotation (CritterModels.SculptedModel turns and sizes it).
    /// </summary>
    public class RiggedModelImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Models/Rigged/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.importAnimation = true;
            mi.bakeAxisConversion = true;
            mi.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            mi.importCameras = false;
            mi.importLights = false;
        }
    }
}
