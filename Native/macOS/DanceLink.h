// Only the parent can publish. Keep one snapshot, independent of UI event traffic.
static NSString *latestDance,*readDance;
static int dancePeers;
static NSArray *allowedApps;
static BOOL matchesDanceApp(void){
    if(!allowedApps.count)return YES;
    for(NSRunningApplication *app in NSWorkspace.sharedWorkspace.runningApplications)
        if(app.bundleIdentifier && [allowedApps containsObject:app.bundleIdentifier])return YES;
    return NO;
}
int MMAudioAllowed(void){
    __block int ok;
    mainCall(^{ok=matchesDanceApp();});
    return ok;
}
const char *MMDancePoll(int *count){
    mainCall(^{
        *count=dancePeers;
        // One connected datagram socket per child. Coalesce adjacent poses
        // on the main thread without consuming close/show or other commands.
        if(petNumber && petTimer.valid){
            for(int i=0;i<16;i++){
                char tag[6];
                if(recv(STDIN_FILENO,tag,sizeof(tag),MSG_DONTWAIT|MSG_PEEK)!=sizeof(tag) ||
                   memcmp(tag,"dance:",sizeof(tag)))break;
                NSString *op=channelRead(STDIN_FILENO);
                if(![op hasPrefix:@"dance:"])break;
                latestDance=[op substringFromIndex:6];
            }
        }
        readDance=latestDance;latestDance=nil;
    });
    return readDance.UTF8String;
}
void MMDancePost(const char *json){
    NSString *message=[@"dance:" stringByAppendingString:[NSString stringWithUTF8String:json]];
    mainCall(^{
        if(petNumber)return;
        for(PetProcess *p in pets.allValues)
            if(!p.closing)channelSend(p.channel.fileDescriptor,message);
    });
}
