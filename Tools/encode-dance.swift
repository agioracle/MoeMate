import AVFoundation
import CoreImage
import Foundation
let root=URL(fileURLWithPath:CommandLine.arguments[1])
let times=try (0..<3).map{try JSONDecoder().decode([Double].self,from:Data(contentsOf:root.appendingPathComponent("\($0)/times.json")))}
let start=times.map{$0.first!}.max()!
let duration=min(4,times.map{$0.last!}.min()!-start)
let writer=try AVAssetWriter(outputURL:root.appendingPathComponent("comparison.mp4"),fileType:.mp4)
let input=AVAssetWriterInput(mediaType:.video,outputSettings:[AVVideoCodecKey:AVVideoCodecType.h264,AVVideoWidthKey:1260,AVVideoHeightKey:600])
let adapter=AVAssetWriterInputPixelBufferAdaptor(assetWriterInput:input,sourcePixelBufferAttributes:[kCVPixelBufferPixelFormatTypeKey as String:kCVPixelFormatType_32BGRA,kCVPixelBufferWidthKey as String:1260,kCVPixelBufferHeightKey as String:600])
writer.add(input);guard writer.startWriting() else{exit(2)}
writer.startSession(atSourceTime:.zero)
let ctx=CIContext(),rgb=CGColorSpaceCreateDeviceRGB()
for frame in 0..<Int(duration*30){autoreleasepool {
    let t=start+Double(frame)/30
    var image=CIImage(color:CIColor(red:0,green:0,blue:0)).cropped(to:CGRect(x:0,y:0,width:1260,height:600))
    for i in 0..<3 {
        let n=times[i].indices.min{abs(times[i][$0]-t)<abs(times[i][$1]-t)}!
        let im=CIImage(contentsOf:root.appendingPathComponent("\(i)/\(n).png"))!
        image=im.transformed(by:CGAffineTransform(translationX:Double(i)*420,y:0)).composited(over:image)
    }
    while !input.isReadyForMoreMediaData && writer.status == .writing {usleep(2000)}
    var buffer:CVPixelBuffer?
    CVPixelBufferPoolCreatePixelBuffer(nil,adapter.pixelBufferPool!,&buffer)
    ctx.render(image,to:buffer!,bounds:CGRect(x:0,y:0,width:1260,height:600),colorSpace:rgb)
    guard adapter.append(buffer!,withPresentationTime:CMTime(value:Int64(frame),timescale:30)) else{exit(3)}
}}
input.markAsFinished();let done=DispatchSemaphore(value:0)
writer.finishWriting{done.signal()};done.wait();guard writer.status == .completed else{exit(4)}
print(Int(duration*30),"silent frames")
