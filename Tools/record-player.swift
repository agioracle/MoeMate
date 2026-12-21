// Record one explicitly owned desktop test window directly to a silent video.
import AppKit
import ScreenCaptureKit
import AVFoundation
import Foundation
import Darwin
final class Capture:NSObject,SCStreamOutput {
    let writer:AVAssetWriter,input:AVAssetWriterInput,adapter:AVAssetWriterInputPixelBufferAdaptor
    var first:CMTime?,count=0,dropped=0
    init(_ path:String)throws{
        writer=try AVAssetWriter(outputURL:URL(fileURLWithPath:path),fileType:.mp4)
        input=AVAssetWriterInput(mediaType:.video,outputSettings:[AVVideoCodecKey:AVVideoCodecType.h264,AVVideoWidthKey:420,AVVideoHeightKey:600]);input.expectsMediaDataInRealTime=true
        adapter=AVAssetWriterInputPixelBufferAdaptor(assetWriterInput:input,sourcePixelBufferAttributes:nil)
        writer.add(input)
    }
    func stream(_ stream:SCStream,didOutputSampleBuffer s:CMSampleBuffer,of type:SCStreamOutputType){
        guard type == .screen,let pixels=s.imageBuffer else{return}
        if first==nil{first=s.presentationTimeStamp;guard writer.startWriting() else{return};writer.startSession(atSourceTime:.zero)}
        guard input.isReadyForMoreMediaData else{dropped+=1;return}
        if adapter.append(pixels,withPresentationTime:CMTimeSubtract(s.presentationTimeStamp,first!)){count+=1}
    }
}
@main struct Main {
    static func main() async throws{
        _=NSApplication.shared
        let a=CommandLine.arguments,pid=Int32(CommandLine.arguments[1])!,id=UInt32(CommandLine.arguments[2])!
        let content=try await SCShareableContent.excludingDesktopWindows(true,onScreenWindowsOnly:true)
        guard let w=content.windows.first(where:{$0.windowID==id && $0.owningApplication?.processID==pid && $0.owningApplication?.applicationName.hasPrefix("MoeMate")==true}) else{exit(2)}
        let out=try Capture(a[3]),q=DispatchQueue(label:"movie")
        let config=SCStreamConfiguration();config.width=420;config.height=600;config.capturesAudio=false;config.showsCursor=false
        config.pixelFormat=kCVPixelFormatType_32BGRA;config.minimumFrameInterval=CMTime(value:1,timescale:30)
        let stream=SCStream(filter:SCContentFilter(desktopIndependentWindow:w),configuration:config,delegate:nil)
        try stream.addStreamOutput(out,type:.screen,sampleHandlerQueue:q);try await stream.startCapture()
        let seconds=a.count>4 ? min(28800,max(2,Double(a[4]) ?? 150)):150
        for _ in 0..<Int(seconds*20){if kill(pid,0) != 0{break};try await Task.sleep(nanoseconds:50000000)}
        try? await stream.stopCapture()
        q.sync{out.input.markAsFinished()}
        await out.writer.finishWriting()
        guard out.writer.status == .completed && out.count>40 else{print(out.writer.error as Any);exit(3)}
        print("Recorded",out.count,"dropped",out.dropped)
    }
}
