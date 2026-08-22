#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using TMPro;

namespace HommClone.Editor
{
    public static class EmojiFontAssetHelper
    {
        [MenuItem("Tools/HoMM V/Clean & Reset TMP Fallbacks")]
        public static void CleanFallbackList()
        {
            var tmpSettings = TMP_Settings.instance;
            if (tmpSettings != null)
            {
                var list = TMP_Settings.fallbackFontAssets;
                if (list != null)
                {
                    list.RemoveAll(item => item == null);
                    EditorUtility.SetDirty(tmpSettings);
                    AssetDatabase.SaveAssets();
                }
            }
            Debug.Log("[EmojiFontAssetHelper] Lista TMP Fallback Font Assets a fost curățată de referințe invalide!");
        }

        [MenuItem("Tools/HoMM V/Open Font Asset Creator for Emojis")]
        public static void OpenFontAssetCreator()
        {
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Font Asset Creator");
            EditorUtility.DisplayDialog(
                "Creare Font Asset Emoji în Unity",
                "Pentru a crea fontul de emoticoane fără erori de textură:\n\n" +
                "1. La 'Source Font File', selectează 'seguiemj' (aflat în Assets/Fonts/).\n" +
                "2. La 'Character Set', alege 'Unicode Range (HEX)' și pune: 1F300-1F9FF, 2600-27BF, 20-7E\n" +
                "3. Apasă 'Generate Font Atlas', apoi 'Save' în folderul Assets/Fonts/.\n" +
                "4. Deschide Edit -> Project Settings -> TextMeshPro -> Settings,\n" +
                "   și adaugă fontul salvat în 'Fallback Font Assets List'.",
                "Am înțeles!"
            );
        }
    }
}
#endif
