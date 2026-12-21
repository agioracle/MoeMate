// Record only explicitly owned test windows. Audio and pointer capture are disabled.
import ScreenCaptureKit
import CoreImage
import AppKit
final class Capture:NSObject,SCStreamOutput {
    let ctx=CIContext()
    let folder:URL
    var times=[Double]()
    init(_ path:URL){folder=path}
    func stream(_ stream:SCStream,didOutputSampleBuffer s:CMSampleBuffer,of type:SCStreamOutputType){
        guard type == .screen,let buffer=s.imageBuffer else{return}
        do {
            try ctx.writePNGRepresentation(of:CIImage(cvPixelBuffer:buffer),to:folder.appendingPathComponent("\(times.count).png"),format:.RGBA8,colorSpace:CGColorSpace(name:CGColorSpace.sRGB)!)
            times.append(s.presentationTimeStamp.seconds)
        }catch{print(error)}
    }
}
@main struct Main {
    static func main() async throws {
        let a=CommandLine.arguments
        let content=try await SCShareableContent.excludingDesktopWindows(true,onScreenWindowsOnly:true)
        let folder=URL(fileURLWithPath:a[1])
        try FileManager.default.createDirectory(at:folder,withIntermediateDirectories:true)
        var streams=[SCStream](),outputs=[Capture](),queues=[DispatchQueue]()
        for n in 0..<3 {
            let pid=Int32(a[2+n*2])!,id=UInt32(a[3+n*2])!
            guard let w=content.windows.first(where:{$0.windowID==id && $0.owningApplication?.processID==pid && $0.owningApplication?.applicationName.hasPrefix("MoeMate")==true}) else {exit(2)}
            let path=folder.appendingPathComponent("\(n)")
            try FileManager.default.createDirectory(at:path,withIntermediateDirectories:true)
            let out=Capture(path),q=DispatchQueue(label:"record-\(n)")
            let c=SCStreamConfiguration()
            c.width=420;c.height=600;c.capturesAudio=false;c.showsCursor=false
            c.minimumFrameInterval=CMTime(value:1,timescale:60)
            let stream=SCStream(filter:SCContentFilter(desktopIndependentWindow:w),configuration:c,delegate:nil)
            try stream.addStreamOutput(out,type:.screen,sampleHandlerQueue:q)
            streams.append(stream);outputs.append(out);queues.append(q)
        }
        for s in streams{try await s.startCapture()}
        try await Task.sleep(nanoseconds:4000000000)
        for s in streams{try await s.stopCapture()}
        for (i,out) in outputs.enumerated(){try queues[i].sync{
            try JSONEncoder().encode(out.times).write(to:out.folder.appendingPathComponent("times.json"))
            print(i,out.times.count)
        }}
    }
}
