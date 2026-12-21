using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;

namespace MoeMate.Vrm
{
    sealed partial class VrmSession
    {
        // VRM 0.x in particular may use one mouth shape for both a vowel and joy.
        // Keep the expression's other shapes, including eyes and brows, untouched.
        sealed class SharedMouth
        {
            public SkinnedMeshRenderer mesh;
            public int index;
            public readonly List<(int channel,float amount)> vowels=new();
            public bool expression;
        }
        SharedMouth[] sharedMouth=Array.Empty<SharedMouth>();
        float articulation;
        void FindSharedMouth(){
            var targets=new Dictionary<(string path,int index),SharedMouth>();
            foreach(var (preset,clip) in instance.Vrm.Expression.Clips){
                if(!clip || clip.MorphTargetBindings==null)continue;
                var key=new ExpressionKey(preset,clip.name);
                if(key.IsBlink || key.IsLookAt)continue;
                int channel=Array.IndexOf(keys,key);
                if(channel<0)continue;
                foreach(var binding in clip.MorphTargetBindings){
                    if(binding.Weight<=0)continue;
                    var id=(binding.RelativePath,binding.Index);
                    if(!targets.TryGetValue(id,out var shared)){
                        var node=string.IsNullOrEmpty(binding.RelativePath)?root:root.Find(binding.RelativePath);
                        if(!node || !node.TryGetComponent<SkinnedMeshRenderer>(out var mesh) || !mesh.sharedMesh ||
                           binding.Index<0 || binding.Index>=mesh.sharedMesh.blendShapeCount)continue;
                        shared=new SharedMouth{mesh=mesh,index=binding.Index};
                        targets.Add(id,shared);
                    }
                    if(key.IsMouth)shared.vowels.Add((channel,binding.Weight*100));
                    else shared.expression=true;
                }
            }
            sharedMouth=targets.Values.Where(t=>t.expression && t.vowels.Count>0).ToArray();
        }
        void MixSharedMouth(in AvatarFrame frame){
            if(sharedMouth.Length==0)return;
            float activity=Mathf.Max(frame.Mouth,Mathf.Max(frame.Reaction.Chew,frame.Reaction.Yawn));
            articulation=Mathf.MoveTowards(articulation,activity>.01f?1:0,Mathf.Min(frame.Delta,.1f)*(activity>.01f?18:5));
            foreach(var shared in sharedMouth){
                float vowel=0;
                foreach(var (channel,amount) in shared.vowels)vowel+=lastWeight[channel]*amount;
                float raw=shared.mesh.GetBlendShapeWeight(shared.index);
                // Respect the runtime's binary expressions and overrides. Never reactivate a suppressed vowel.
                float driven=Mathf.Clamp(vowel,0,Mathf.Min(100,raw));
                float remainder=Mathf.Max(0,raw-driven);
                float mixed=driven+Mathf.Min(100-driven,remainder)*(1-.88f*articulation);
                shared.mesh.SetBlendShapeWeight(shared.index,mixed);
            }
        }
    }
}
