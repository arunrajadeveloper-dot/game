using UnityEditor;
using UnityEngine;

public class CutsceneSpriteImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (path.IndexOf("/Resources/Cutscene/", System.StringComparison.Ordinal) < 0)
            return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.spritePixelsPerUnit = 100f;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = path.Contains("bg_street") ? 4096 : 2048;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        bool center = path.Contains("bg_street");
        settings.spriteAlignment = center ? (int)SpriteAlignment.Center : (int)SpriteAlignment.BottomCenter;
        settings.spritePivot = center ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.alphaIsTransparency = true;
        importer.SetTextureSettings(settings);
    }

    public static void VerifySprites()
    {
        string[] names =
        {
            "bg_street", "truck_drive", "truck_reverse", "truck_rear",
            "woman_stand_blue", "woman_stand_wave", "woman_stand_two",
            "woman_stand_yellow", "woman_stand_pink_yellow",
            "woman_walk_blue_a", "woman_walk_blue_b", "woman_walk_blue_c",
            "woman_walk_yellow", "woman_walk_pink",
            "pot_pink", "pot_blue", "pot_yellow", "pot_orange",
            "can_blue", "can_light",
        };

        int missing = 0;
        for (int i = 0; i < names.Length; i++)
        {
            Sprite sprite = Resources.Load<Sprite>("Cutscene/" + names[i]);
            if (sprite == null)
            {
                Debug.LogError("Missing sprite Cutscene/" + names[i]);
                missing++;
            }
            else
            {
                Debug.Log("Sprite OK " + names[i] + " " + sprite.rect.width + "x" + sprite.rect.height);
            }
        }

        EditorApplication.Exit(missing == 0 ? 0 : 1);
    }
}
