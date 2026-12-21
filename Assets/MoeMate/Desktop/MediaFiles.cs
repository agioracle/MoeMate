using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;

namespace MoeMate.Desktop
{
    public static class MediaFiles
    {
        public static bool Supported(string path)=>path!=null && Array.IndexOf(new[]{".wav",".mp3",".ogg",".aif",".aiff",".m4a",".aac",".flac"},Path.GetExtension(path).ToLowerInvariant())>=0;
        public static bool RequiresSystemDecoder(string path){string ext=Path.GetExtension(path)?.ToLowerInvariant();return ext==".m4a" || ext==".aac" || ext==".flac";}
        public static bool CanDecode(string path,bool systemDecoder)=>Supported(path) && (systemDecoder || !RequiresSystemDecoder(path));
        internal sealed class Source : IDisposable {
            public string Path;
            public AudioType Type;
            public bool Temporary;
            public void Dispose(){if(Temporary)try{File.Delete(Path);}catch(IOException){} }
        }
        internal static Source Prepare(string path,string cache,CancellationToken token)
        {
            if(!Supported(path) || !System.IO.Path.IsPathRooted(path))throw new InvalidDataException("Choose a local audio file");
            var file=new FileInfo(path);
            if(!file.Exists || file.Length<4 || file.Length>128L*1024*1024)throw new InvalidDataException("Audio file must be below 128 MiB");
            string ext=file.Extension.ToLowerInvariant();
            AudioType type=ext==".mp3"?AudioType.MPEG:ext==".ogg"?AudioType.OGGVORBIS:ext==".wav"?AudioType.WAV:AudioType.AIFF;
            if(ext!=".m4a" && ext!=".aac" && ext!=".flac")return new Source{Path=file.FullName,Type=type};
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            Directory.CreateDirectory(cache);
            var output=new Source{Path=System.IO.Path.Combine(cache,Guid.NewGuid().ToString("N")+".wav"),Type=AudioType.WAV,Temporary=true};
            try{
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                MacSystemJob.Run(1,file.FullName,output.Path,null,30000,256L*1024*1024,token);
#else
                var info=new ProcessStartInfo("/usr/bin/afconvert") {UseShellExecute=false,CreateNoWindow=true};
                string Q(string value)=>"\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
                info.Arguments="-f WAVE -d LEI16@48000 "+Q(file.FullName)+" "+Q(output.Path);
                using var process=Process.Start(info);
                var clock=Stopwatch.StartNew();
                try{
                    while(!process.WaitForExit(40)){
                        token.ThrowIfCancellationRequested();
                        if(clock.ElapsedMilliseconds>30000 || new FileInfo(output.Path) is var f && f.Exists && f.Length>256L*1024*1024)
                            throw new InvalidDataException("Audio conversion exceeds the limit");
                    }
                    token.ThrowIfCancellationRequested();
                    if(process.ExitCode!=0 || new FileInfo(output.Path).Length>256L*1024*1024)throw new InvalidDataException("Audio conversion failed");
                }finally{if(!process.HasExited){process.Kill();process.WaitForExit();}}
#endif
                return output;
            }catch{output.Dispose();throw;}
#else
            throw new NotSupportedException("This audio format requires the macOS decoder");
#endif
        }
    }
}
