// Switch only the default output and restore it before exit. Never change volume.
import CoreAudio
import Foundation
var key=AudioObjectPropertyAddress(mSelector:kAudioHardwarePropertyDefaultOutputDevice,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain)
var saved=AudioDeviceID(0),size=UInt32(MemoryLayout<AudioDeviceID>.size)
guard AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject),&key,0,nil,&size,&saved)==noErr else{exit(2)}
var devicesKey=AudioObjectPropertyAddress(mSelector:kAudioHardwarePropertyDevices,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain)
var bytes=UInt32(0)
AudioObjectGetPropertyDataSize(AudioObjectID(kAudioObjectSystemObject),&devicesKey,0,nil,&bytes)
var devices=[AudioDeviceID](repeating:0,count:Int(bytes)/4)
AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject),&devicesKey,0,nil,&bytes,&devices)
let name=CommandLine.arguments[1]
for var device in devices {
    var property=AudioObjectPropertyAddress(mSelector:kAudioObjectPropertyName,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain)
    var label:CFString="" as CFString
    var length=UInt32(MemoryLayout<CFString>.size)
    AudioObjectGetPropertyData(device,&property,0,nil,&length,&label)
    if label as String != name || device==saved {continue}
    defer {
        let status=AudioObjectSetPropertyData(AudioObjectID(kAudioObjectSystemObject),&key,0,nil,size,&saved)
        print("restored",saved,status)
    }
    guard AudioObjectSetPropertyData(AudioObjectID(kAudioObjectSystemObject),&key,0,nil,size,&device)==noErr else {exit(3)}
    print("switched",device,label)
    Thread.sleep(forTimeInterval:3)
    break
}
