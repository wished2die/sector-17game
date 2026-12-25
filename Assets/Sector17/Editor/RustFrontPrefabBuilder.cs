#if UNITY_EDITOR
using System.IO;
using Sector17;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sector17.Editor
{
    /// <summary>Rebuild the real title & load prefab only on request; never touches a user's loaded scene.</summary>
    public static class RustFrontPrefabBuilder
    {
        public const string DirectoryPath="Assets/UI/RustStyle/FrontEnd/Resources/Sector17/FrontEnd";
        [MenuItem("Sector 17/UI/Rebuild industrial title and loading prefabs")]
        public static void Generate()
        {
            Directory.CreateDirectory(DirectoryPath);
            var stage=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            GameObject root=null;
            try{
                root=new GameObject("MainMenu",typeof(RectTransform));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,stage);
                var view=root.AddComponent<RustFrontCanvas>();view.Compose();
                foreach(var text in root.GetComponentsInChildren<TMP_Text>(true)){
                    // Runtime SDF instances cannot be persisted in a prefab, so bind the credited
                    // typeface again on instantiate; baked project font assets remain untouched.
                    if(text.font && !EditorUtility.IsPersistent(text.font)){text.font=null;text.fontSharedMaterial=null;}
                }
                var loading=root.transform.Find("Loading");
                if(!loading)throw new System.InvalidOperationException("Missing authored loading tree");
                PrefabUtility.SaveAsPrefabAsset(loading.gameObject,DirectoryPath+"/LoadingScreen.prefab",out bool ls);
                PrefabUtility.SaveAsPrefabAsset(root,DirectoryPath+"/MainMenu.prefab",out bool ms);
                if(!ls||!ms)throw new System.IO.IOException("Could not save title/loading prefab");
            }finally{
                if(root)Object.DestroyImmediate(root);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(stage);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
