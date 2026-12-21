// Window-only, silent, timestamped lossless frame sequence. No clicks.
import ScreenCaptureKit
import AppKit
import CoreImage
func now() -> Double { CMClockGetTime(CMClockGetHostTimeClock()).seconds }
final class Recorder:NSObject, SCStreamOutput {
    let ctx=CIContext()
    let folder=URL(fileURLWithPath:CommandLine.arguments[3])
    var stamps=[Double]()
    func stream(_ stream:SCStream,didOutputSampleBuffer s:CMSampleBuffer,of type:SCStreamOutputType) {
        guard type == .screen, let buf=s.imageBuffer else{return}
        autoreleasepool {
            let im=CIImage(cvPixelBuffer:buf)
            let file=folder.appendingPathComponent("\(stamps.count).png")
            do {
                try ctx.writePNGRepresentation(of:im,to:file,format:.RGBA8,colorSpace:CGColorSpace(name:CGColorSpace.sRGB)!)
                stamps.append(s.presentationTimeStamp.seconds)
            } catch { print(error) }
        }
    }
}
@main struct Main {
    static func main() async {
        do { try await capture() } catch {print(error);exit(6)}
    }
    static func capture() async throws {
        let a=CommandLine.arguments
        let content=try await SCShareableContent.excludingDesktopWindows(true,onScreenWindowsOnly:true)
        guard let w=content.windows.first(where:{$0.windowID==UInt32(a[2]) && $0.owningApplication?.processID==Int32(a[1])}),
              let name=w.owningApplication?.applicationName, name.hasPrefix("MoeMate"),
              let original=CGEvent(source:nil)?.location else {exit(3)}
        let b=a.dropFirst(4).map{Double($0)!}
        let box=CGRect(x:w.frame.width*b[2]/b[0],y:w.frame.height*b[3]/b[1],width:w.frame.width*b[4]/b[0],height:w.frame.height*b[5]/b[1])
        let h=box.height
        guard h>40, h<w.frame.height,box.width<h else {print(box);exit(4)}
        let half=max(0.39,min(0.86,w.frame.width/h*0.45))
        let crop=w.frame.width<400 ? CGRect(origin:.zero,size:w.frame.size) : CGRect(x:box.midX-h*half,y:box.minY-h*0.16,width:h*half*2,height:h*1.22).intersection(CGRect(origin:.zero,size:w.frame.size))
        let config=SCStreamConfiguration()
        config.capturesAudio=false
        config.showsCursor=false
        config.backgroundColor=CGColor.clear
        config.ignoreShadowsSingleWindow=true
        config.sourceRect=crop
        config.height=540
        config.width=Int(540*crop.width/crop.height)
        config.minimumFrameInterval=CMTime(value:1,timescale:30)
        let out=Recorder(),q=DispatchQueue(label:"frames")
        let stream=SCStream(filter:SCContentFilter(desktopIndependentWindow:w),configuration:config,delegate:nil)
        try stream.addStreamOutput(out,type:.screen,sampleHandlerQueue:q)
        try await stream.startCapture()
        var last=original
        func untouched()->Bool {
            guard let point=CGEvent(source:nil)?.location else{return false}
            return NSEvent.pressedMouseButtons==0 && hypot(point.x-last.x,point.y-last.y)<4
        }
        defer {if untouched(){CGWarpMouseCursorPosition(original)}}
        let t0=now()+0.45
        var rows="seconds,dx,dy,errorPt\n"
        for i in 0...240 {
            let t=Double(i)/60
            let delay=t0+t-now()
            if delay>0 {try await Task.sleep(nanoseconds:UInt64(delay*1e9))}
            let u=min(1,max(0,(t-0.4)/3.2))
            let x=0.31*sin(2*Double.pi*u),y=0.18+0.47*pow(sin(Double.pi*u),2)
            let p=CGPoint(x:w.frame.minX+box.midX+x*h,y:w.frame.minY+box.minY+y*h)
            guard w.frame.contains(p),content.displays.contains(where:{$0.frame.contains(p)}) else {throw CocoaError(.userCancelled)}
            guard untouched(), CGWarpMouseCursorPosition(p) == .success else { throw CocoaError(.userCancelled) }
            last=p
            let sent=now()-t0
            try await Task.sleep(nanoseconds:5000000)
            let actual=CGEvent(source:nil)!.location
            rows+="\(sent),\(x),\(y),\(hypot(actual.x-p.x,actual.y-p.y))\n"
        }
        try await Task.sleep(nanoseconds:500000000)
        try await stream.stopCapture()
        try q.sync {
            print(name,box,crop,out.stamps.count)
            try JSONEncoder().encode(out.stamps.map{$0-t0}).write(to:out.folder.appendingPathComponent("times.json"))
            try rows.write(to:out.folder.appendingPathComponent("path.csv"),atomically:true,encoding:.utf8)
        }
    }
}
