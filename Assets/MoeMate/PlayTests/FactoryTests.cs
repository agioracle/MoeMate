using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace MoeMate.PlayTests {
    public class FactoryTests {
        sealed class Backend:MoeMate.Model3.IModel3Backend {
            public System.Threading.Tasks.Task<IAvatarSession> CreateAsync(string path,System.Collections.Generic.IReadOnlyDictionary<string,byte[]> files,System.Threading.CancellationToken token)=>System.Threading.Tasks.Task.FromException<IAvatarSession>(new System.NotSupportedException("Test backend"));
        }
        [Test] public void CubismRegistrationHasOwnedLifetime(){
            Assert.False(Model3.CubismRuntime.Available);
            System.Func<Camera,Model3.IModel3Backend> provider=camera=>new Backend();
            var first=Model3.CubismRuntime.Register(provider);
            var second=Model3.CubismRuntime.Register(provider);
            first.Dispose();Assert.True(Model3.CubismRuntime.Available);Assert.True(UnityHost.AvatarFactory.IsAvailable("model3"));
            second.Dispose();Assert.False(Model3.CubismRuntime.Available);Assert.False(UnityHost.AvatarFactory.IsAvailable("model3"));
        }
        [UnityTest] public IEnumerator FactoryLoadsPuffAndExposesCapabilities(){
            CollectionAssert.Contains(UnityHost.AvatarFactory.Available,"flat");
            CollectionAssert.Contains(UnityHost.AvatarFactory.Available,"vrm");
            var camera=new GameObject("Factory camera").AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=1;
            camera.transform.SetPositionAndRotation(Vector3.forward*4,Quaternion.Euler(0,180,0));
            using(var host=UnityHost.AvatarFactory.Create(camera)){
                var task=host.SwitchAsync(Path.GetFullPath("Samples/Minimal/StreamingAssets/Puff.moe2d"));
                while(!task.IsCompleted)yield return null;
                Assert.False(task.IsFaulted,task.Exception?.ToString());Assert.True(task.Result);
                Assert.True(host.Supports(Feature.Mouth));Assert.False(host.Supports(Feature.Humanoid));
                host.Current.ApplyFrame(new AvatarFrame{Zoom=1,Mouth=1,Delta=.02f});
            }
            Object.Destroy(camera.gameObject);
        }
    }
}
