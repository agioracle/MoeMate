using UnityEditor;
using UnityEngine;

namespace MoeMate.Editor
{
    public static class DesktopSettings
    {
        [MenuItem("MoeMate/Configure desktop player")]
        public static void Configure()
        {
            PlayerSettings.companyName="MoeMate";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"org.moemate.desktop");
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth=420;
            PlayerSettings.defaultScreenHeight=600;
            PlayerSettings.allowFullscreenSwitch=false;
            PlayerSettings.runInBackground=true;
            PlayerSettings.preserveFramebufferAlpha=true;
            PlayerSettings.SplashScreen.show=false;
            var graphics=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var shaders=graphics.FindProperty("m_AlwaysIncludedShaders");
            foreach(var name in new[]{"VRM10/MToon10","UniGLTF/UniUnlit"})
            {
                var shader=Shader.Find(name);
                if(!shader) throw new System.InvalidOperationException(name);
                bool present=false;
                for(int i=0;i<shaders.arraySize;i++)
                    present |= shaders.GetArrayElementAtIndex(i).objectReferenceValue==shader;
                if(!present) shaders.GetArrayElementAtIndex(shaders.arraySize++).objectReferenceValue=shader;
            }
            // Unity strips Standard when the empty boot scene has no materials.
            const string resources="Assets/MoeMate/Resources";
            if(!AssetDatabase.IsValidFolder(resources)) AssetDatabase.CreateFolder("Assets/MoeMate","Resources");
            var standard=Shader.Find("Standard");
            for(int i=0;i<16;i++)
            {
                string path=resources+"/Pbr"+i+".mat";
                if(AssetDatabase.LoadAssetAtPath<Material>(path))continue;
                var material=new Material(standard);
                if((i&1)!=0)material.EnableKeyword("_NORMALMAP");
                if((i&2)!=0)material.EnableKeyword("_METALLICGLOSSMAP");
                if((i&4)!=0)material.EnableKeyword("_EMISSION");
                if((i&8)!=0)material.EnableKeyword("_ALPHABLEND_ON");
                AssetDatabase.CreateAsset(material,path);
            }
            graphics.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
