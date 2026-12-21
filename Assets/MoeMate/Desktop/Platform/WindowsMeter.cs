#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MoeMate.Desktop
{
    // IAudioMeterInformation on eRender. No WASAPI buffers, recording or microphone access.
    internal sealed class WindowsMeter : IDisposable
    {
        [DllImport("ole32")] static extern int CoInitializeEx(IntPtr reserved,uint model);
        [DllImport("ole32")] static extern void CoUninitialize();
        [DllImport("ole32")] static extern int CoCreateInstance(ref Guid cls,IntPtr outer,int context,ref Guid iid,out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetEndpoint(IntPtr self,int flow,int role,out IntPtr endpoint);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Activate(IntPtr self,ref Guid iid,int context,IntPtr activation,out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Peak(IntPtr self,out float value);
        static T Method<T>(IntPtr ptr,int slot) where T:Delegate=>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(ptr),slot*IntPtr.Size));
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int GetId(IntPtr self,out IntPtr id);
        string endpointId;
        static string Id(IntPtr endpoint){
            IntPtr text=IntPtr.Zero;
            try{return Method<GetId>(endpoint,5)(endpoint,out text)>=0?Marshal.PtrToStringUni(text):null;}
            finally{if(text!=IntPtr.Zero)Marshal.FreeCoTaskMem(text);}
        }
        string DefaultId(){
            IntPtr devices=IntPtr.Zero,endpoint=IntPtr.Zero;
            try{
                Guid cls=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"),iid=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
                if(CoCreateInstance(ref cls,IntPtr.Zero,1,ref iid,out devices)<0 || Method<GetEndpoint>(devices,4)(devices,0,1,out endpoint)<0)return null;
                return Id(endpoint);
            }finally{if(endpoint!=IntPtr.Zero)Marshal.Release(endpoint);if(devices!=IntPtr.Zero)Marshal.Release(devices);}
        }
        IntPtr meter;
        Peak peak;
        bool initialized;
        int hits,packets;
        float last=-1,prior;
        public bool Enabled {get;private set;}
        public void Start(bool active){
            Dispose();Enabled=active;
            if(!active)return;
            IntPtr devices=IntPtr.Zero,endpoint=IntPtr.Zero;
            try{
                int rc=CoInitializeEx(IntPtr.Zero,2);
                initialized=rc>=0;
                if(!initialized && rc!=unchecked((int)0x80010106))return;
                Guid cls=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
                Guid enumerator=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
                Guid audioMeter=new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
                if(CoCreateInstance(ref cls,IntPtr.Zero,1,ref enumerator,out devices)<0)return;
                if(Method<GetEndpoint>(devices,4)(devices,0,1,out endpoint)<0)return;
                if(Method<Activate>(endpoint,3)(endpoint,ref audioMeter,1,IntPtr.Zero,out meter)<0)return;
                endpointId=Id(endpoint);peak=Method<Peak>(meter,3);
            }finally{
                if(endpoint!=IntPtr.Zero)Marshal.Release(endpoint);
                if(devices!=IntPtr.Zero)Marshal.Release(devices);
            }
        }
        public int Read(float[] metrics,float threshold,bool checkDevice=false){
            if(!Enabled)return 0;
            if(checkDevice && DefaultId()!=endpointId)Start(true);
            if(peak==null || peak(meter,out float value)<0)return -2;
            float t=Time.realtimeSinceStartup;
            if(value>=threshold && value>prior*1.45f && t-last>.2f){last=t;hits++;}
            prior=value;
            metrics[0]=value;metrics[1]=hits;metrics[2]=t-last;metrics[3]=++packets;
            return 2;
        }
        public void Dispose(){
            peak=null;endpointId=null;
            if(meter!=IntPtr.Zero){Marshal.Release(meter);meter=IntPtr.Zero;}
            if(initialized){CoUninitialize();initialized=false;}
            hits=packets=0;last=-1;prior=0;Enabled=false;
        }
    }
}
#endif
