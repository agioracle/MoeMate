using UnityEngine;
using System.Collections.Generic;

namespace MoeMate.Desktop
{
    sealed class PropView : System.IDisposable
    {
        readonly Camera camera;
        readonly GameObject root=new GameObject("Handheld");
        readonly Dictionary<Prop,GameObject> models=new();
        readonly Dictionary<string,Material> paints=new();
        Vector2 last;
        float lean,speed;
        Prop showing;
        public PropView(Camera camera)
        {
            this.camera=camera;
            root.SetActive(false);
        }
        GameObject Create(Prop id)
        {
            var group=new GameObject(id.ToString());
            group.transform.SetParent(root.transform,false);
            void Part(string color,float x,float y,float z,float w,float h,float d,bool round=false,float angle=0)
            {
                var obj=GameObject.CreatePrimitive(round?PrimitiveType.Sphere:PrimitiveType.Cylinder);
                Object.Destroy(obj.GetComponent<Collider>());
                obj.transform.SetParent(group.transform,false);
                obj.transform.localPosition=new Vector3(x,y,z);
                obj.transform.localScale=new Vector3(w,round?h:h/2,d);
                obj.transform.localRotation=Quaternion.Euler(0,0,angle);
                if(!paints.TryGetValue(color,out var paint))
                {
                    ColorUtility.TryParseHtmlString("#"+color,out var value);
                    paints[color]=paint=new Material(Resources.Load<Shader>("Prop")){color=value};
                }
                obj.GetComponent<Renderer>().sharedMaterial=paint;
            }
            if(id==Prop.Smoothie)
            {
                Part("FA7194",0,0,0,.125f,.16f,.125f);
                Part("FFEEDE",0,.08f,0,.145f,.02f,.145f);
                Part("FFE8A1",0,.09f,0,.12f,.07f,.12f,true);
                Part("29A199",.021f,.139f,0,.015f,.12f,.015f,false,-17);
                Part("FFF4DD",0,0,.061f,.062f,.062f,.012f,true);
                Part("D83E58",0,0,.069f,.035f,.035f,.009f,true);
            }
            else if(id==Prop.Cake)
            {
                Part("8ACCD5",0,-.067f,0,.244f,.015f,.244f);
                Part("F8BC66",0,0,0,.196f,.12f,.196f);
                Part("FB638C",0,-.006f,0,.198f,.022f,.198f);
                Part("FFF3DA",0,.06f,0,.207f,.027f,.207f);
                for(int i=0;i<8;i++)
                    Part("FFFBF3",.078f*Mathf.Cos(i*Mathf.PI/4),.08f,.078f*Mathf.Sin(i*Mathf.PI/4),.045f,.044f,.045f,true);
                Part("DC2745",0,.101f,0,.068f,.085f,.068f,true);
                Part("52B67F",.01f,.144f,0,.06f,.014f,.04f,true,18);
            }
            else
            {
                Part("FF913C",0,0,0,.164f,.164f,.164f,true);
                Part("FFF5C3",0,0,0,.165f,.029f,.165f,false,35);
            }
            return group;
        }
        public bool HasCustom=>models.ContainsKey(Prop.Custom);
        public void Install(GameObject model)
        {
            if(showing==Prop.Custom){showing=Prop.None;root.SetActive(false);}
            if(models.TryGetValue(Prop.Custom,out var old))
            {
                old.SetActive(false); Object.Destroy(old); models.Remove(Prop.Custom);
            }
            if(!model)return;
            model.transform.SetParent(root.transform,false);
            models.Add(Prop.Custom,model);
        }
        Prop decoration;
        float reveal;
        public void StateObject(Prop item)=>decoration=item==Prop.Custom && !HasCustom?Prop.None:item;
        public void Draw(CompanionLife life,Vector2 cursor,float dt)
        {
            bool decorative=life.Item==Prop.None && decoration!=Prop.None;
            var item=decorative?decoration:life.Item;
            decoration=Prop.None;
            if(decorative)cursor=new Vector2(.77f,.62f);
            if(showing!=item)
            {
                if(showing!=Prop.None)models[showing].SetActive(false);
                showing=item;reveal=0;
                root.SetActive(showing!=Prop.None);
                if(showing==Prop.None)return;
                if(!models.ContainsKey(showing))models[showing]=Create(showing);
                models[showing].SetActive(true);last=cursor;lean=speed=0;
            }
            if(showing==Prop.None)return;
            var pos=cursor;
            float aim=Mathf.Clamp((cursor.x-last.x)*camera.pixelWidth*.7f,-25,25);
            last=cursor;
            float omega=2*Mathf.PI;
            for(float left=Mathf.Min(.1f,dt);left>0;left-=1f/90)
            {
                float step=Mathf.Min(left,1f/90);
                speed+=step*(omega*omega*(aim-lean)-.7f*omega*speed);
                lean+=step*speed;
            }
            root.transform.position=camera.ViewportToWorldPoint(new Vector3(pos.x,pos.y,1));
            root.transform.rotation=Quaternion.Euler(14,0,lean);
            reveal=Mathf.MoveTowards(reveal,1,dt/.1f);
            root.transform.localScale=Vector3.one*(decorative?reveal:life.Scale);
        }
        public void Dispose()
        {
            Object.Destroy(root);
            foreach(var mat in paints.Values)Object.Destroy(mat);
        }
    }
}
