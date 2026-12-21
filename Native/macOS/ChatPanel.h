#include "SpeechCards.h"
#include "Spotlight.h"
@interface MMConversation : NSObject <NSWindowDelegate>
@property(nonatomic,strong) PetalPanel *panel;
@property(nonatomic,strong) NSView *conversation,*inputFrame;
@property(nonatomic,strong) NSButton *expand,*review;
@property(nonatomic,strong) NSScrollView *transcript;
@property(nonatomic) BOOL reading;
@property(nonatomic,strong) Spotlight *hero;
@property(nonatomic,strong) SpeechCards *history;
@property(nonatomic,strong) NSTextField *input,*status;
@property(nonatomic) NSRange activeClause;
@property(nonatomic) BOOL plainReply;
-(void)emphasize:(NSRange)clause;
@end

@implementation MMConversation
-(void)emphasize:(NSRange)clause {
    if(NSEqualRanges(clause,_activeClause))return;
    if(_activeClause.length && NSMaxRange(_activeClause)<=_history.string.length)
        [_history.layoutManager removeTemporaryAttribute:NSForegroundColorAttributeName forCharacterRange:_activeClause];
    _activeClause=clause;
    if(!clause.length)return;
    [_history finishReveal];
    [_history.layoutManager addTemporaryAttribute:NSForegroundColorAttributeName value:gold() forCharacterRange:clause];
    [_history scrollRangeToVisible:clause];
}
-(void)windowWillClose:(NSNotification *)note {
    [_history finishReveal];_hero.waiting=NO;
    _input.stringValue=@"";
    queue(@"dialog:{\"action\":\"stop\"}");
}
-(void)apply:(NSControl *)sender {
    NSString *action=sender.identifier;
    NSMutableDictionary *payload=[@{@"action":action} mutableCopy];
    if([action isEqual:@"send"] || [action isEqual:@"speak"]){
        if(!_input.stringValue.length || _input.stringValue.length>16384)return;
        payload[@"input"]=_input.stringValue;
        if([action isEqual:@"send"])_input.stringValue=@"";
    }
    if([action isEqual:@"clear"])_input.stringValue=@"";
    NSData *data=[NSJSONSerialization dataWithJSONObject:payload options:0 error:NULL];
    if(data)queue([@"dialog:" stringByAppendingString:[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding]]);
}
-(void)button:(NSString *)title action:(NSString *)action view:(NSView *)view x:(int)x y:(int)y {
    NSButton *b=[StarButton buttonWithTitle:tr(title) target:self action:@selector(apply:)];
    b.frame=NSMakeRect(x,y,82,32);b.identifier=action;fitControl(b,b.title);[view addSubview:b];
}
-(instancetype)init {
    if(!(self=[super init]))return nil;

    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,550,550)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)_panel.contentView).dialogue=YES;
    _panel.contentView.layer.borderColor=rim().CGColor;
    _panel.contentView.layer.borderWidth=1;
    _panel.appearance=[NSAppearance appearanceNamed:NSAppearanceNameDarkAqua];
    _panel.releasedWhenClosed=NO;_panel.delegate=self;_panel.hidesOnDeactivate=NO;_panel.level=NSFloatingWindowLevel+1;
    NSView *conversation=[[NSView alloc] initWithFrame:NSMakeRect(18,35,514,515)];
    _conversation=conversation;
    [_panel.contentView addSubview:conversation];
    _expand=[NSButton buttonWithTitle:@"" target:self action:@selector(expandChat:)];
    _expand.image=[NSImage imageWithSystemSymbolName:@"arrow.up.left.and.arrow.down.right" accessibilityDescription:tr(@"Chat")];
    _expand.frame=NSMakeRect(294,21,30,32);_expand.bordered=NO;_expand.hidden=YES;
    _expand.contentTintColor=gold();_expand.toolTip=tr(@"Chat");
    [_panel.contentView addSubview:_expand];
    _status=[NSTextField labelWithString:@""];
    _status.frame=NSMakeRect(24,8,502,22);[_panel.contentView addSubview:_status];
    _hero=[[Spotlight alloc] initWithFrame:NSMakeRect(16,553,44,44)];
    [_panel.contentView addSubview:_hero];
    NSScrollView *scroll=[SpeechCards scrollableTextView];
    scroll.frame=NSMakeRect(4,87,506,418);scroll.borderType=NSBezelBorder;
    _transcript=scroll;
    _review=[NSButton buttonWithTitle:@"" target:self action:@selector(toggleHistory:)];
    _review.toolTip=tr(@"Conversation history");_review.accessibilityLabel=_review.toolTip;
    _review.image=[[NSImage imageWithSystemSymbolName:@"clock.arrow.circlepath" accessibilityDescription:_review.toolTip] imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:19 weight:NSFontWeightMedium]];
    _review.bordered=NO;[_panel.contentView addSubview:_review];
    _history=scroll.documentView;_history.editable=NO;_history.automaticLinkDetectionEnabled=NO;_history.textContainerInset=NSMakeSize(30,19);
    _history.drawsBackground=NO;
    _history.selectedTextAttributes=@{NSBackgroundColorAttributeName:gold(),NSForegroundColorAttributeName:plum()};_history.richText=NO;
    _history.minSize=NSMakeSize(0,418);
    scroll.drawsBackground=YES;scroll.backgroundColor=ink(0x1c2a43);
    scroll.borderType=NSNoBorder;scroll.wantsLayer=YES;scroll.layer.cornerRadius=7;
    [conversation addSubview:scroll];
    _inputFrame=[[StarField alloc] initWithFrame:NSMakeRect(4,44,506,34)];
    [conversation addSubview:_inputFrame];
    _input=[NSTextField textFieldWithString:@""];_input.frame=NSMakeRect(14,6,478,21);
    _input.identifier=@"send";_input.usesSingleLineMode=YES;_input.target=self;_input.action=@selector(apply:);
    _input.placeholderString=tr(@"Message");_input.cell.sendsActionOnEndEditing=NO;
    [_inputFrame addSubview:_input];[(StarField *)_inputFrame bind:_input dark:YES];
    int x=0;
    for(NSString *title in @[@"Send",@"Speak",@"Pause",@"Stop",@"Replay",@"Clear"]){
        [self button:title action:title.lowercaseString view:conversation x:x y:0];x+=86;
    }
    for(NSView *v in conversation.subviews)if(v!=scroll)petalControl(v);
    for(NSView *item in conversation.subviews)if([item isKindOfClass:NSButton.class]){
        NSButton *b=(id)item;BOOL primary=[b.identifier isEqual:@"send"];
        b.layer.cornerRadius=16;b.layer.backgroundColor=(primary?gold():ink(0x344561)).CGColor;
        b.layer.borderColor=[rim() colorWithAlphaComponent:.55].CGColor;
        b.attributedTitle=panelString(b.title,14,.2,86,primary?plum():ivory());
    }
    int n=0;
    for(NSString *question in @[@"How is your day going?",@"Let's watch the stars."]){
        NSButton *b=[StarButton buttonWithTitle:tr(question) target:self action:@selector(prompt:)];
        b.frame=NSMakeRect(5+255*n++,87,247,31);b.bordered=NO;b.wantsLayer=YES;
        b.layer.cornerRadius=15;b.layer.backgroundColor=ink(0x334664).CGColor;
        b.layer.borderColor=[rim() colorWithAlphaComponent:.55].CGColor;b.layer.borderWidth=1;
        b.attributedTitle=panelString(b.title,14,0,232,ivory());b.toolTip=b.title;
        [conversation addSubview:b];
    }
    _status.textColor=gold();_status.font=roundFont(12,NSFontWeightMedium);
    _input.font=roundFont(15,NSFontWeightRegular);
    _input.focusRingType=NSFocusRingTypeNone;
    _input.bordered=NO;_input.bezeled=NO;_input.drawsBackground=NO;
    _input.textColor=ivory();
    _input.placeholderAttributedString=[[NSAttributedString alloc] initWithString:tr(@"Message") attributes:@{NSForegroundColorAttributeName:ink(0xb6bbc7)}];
    [self layoutConversation];
    return self;
}
-(void)prompt:(NSButton *)sender{
    // A suggestion only prepares a draft. Never overwrite the user's current input.
    if(!_input.stringValue.length)_input.stringValue=sender.title;
    [_panel makeFirstResponder:_input];
}
-(void)layoutConversation {
    CGFloat height=_reading?600:362;
    _panel.design=NSMakeSize(550,height);
    _conversation.frame=NSMakeRect(18,35,514,height-85);
    _transcript.frame=NSMakeRect(4,128,506,height-223);
    _history.minSize=NSMakeSize(0,NSHeight(_transcript.contentView.bounds));
    _hero.frame=NSMakeRect(16,height-47,44,44);
    _review.frame=NSMakeRect(468,height-40,32,32);
    _history.reviewing=_reading;_history.needsDisplay=YES;
    _review.contentTintColor=_reading?gold():ivory();
    _panel.closeButton.frame=NSMakeRect(511,height-40,32,32);
    [_panel positionBack];
    if(_panel.visible)dockWindow(_panel,_panel.design,NO);
    [_history scrollRangeToVisible:NSMakeRange(_history.string.length,0)];
}
-(void)toggleHistory:(id)sender{
    _reading=!_reading;[self layoutConversation];
    starArrive(_transcript);
}
-(void)expandChat:(id)sender {[self compact:NO];[_panel makeFirstResponder:_input];}
-(void)compact:(BOOL)compact {
    PetalBackdrop *surface=(id)_panel.contentView;
    if(surface.compose==compact)return;
    surface.compose=compact;surface.needsDisplay=YES;
    surface.wantsLayer=YES;surface.layer.masksToBounds=YES;surface.layer.cornerRadius=compact?20:15;
    _panel.closeButton.frame=compact?NSMakeRect(330,21,30,32):NSMakeRect(511,562,32,32);
    _panel.design=compact?NSMakeSize(371,74):NSMakeSize(550,600);
    _review.hidden=_hero.hidden=_status.hidden=_conversation.hidden=compact;_expand.hidden=!compact;
    BOOL focused=_input.currentEditor!=nil;
    [_inputFrame removeFromSuperview];
    [(compact?surface:_conversation) addSubview:_inputFrame];
    _inputFrame.frame=compact?NSMakeRect(18,20,_panel.returnAction?237:271,34):NSMakeRect(4,44,506,34);
    [_panel positionBack];
    _input.frame=NSMakeRect(14,6,NSWidth(_inputFrame.frame)-28,21);
    _input.placeholderAttributedString=[[NSAttributedString alloc] initWithString:tr(compact?@"Talk to me!":@"Message") attributes:@{NSForegroundColorAttributeName:ink(0xb6bbc7)}];
    if(!compact)[self layoutConversation];
    else if(_panel.visible)dockWindow(_panel,_panel.design,NO);
    if(focused)[_panel makeFirstResponder:_input];
}
-(void)show:(NSDictionary *)data open:(BOOL)open {
    BOOL empty=![(NSArray *)data[@"lines"] count] && ![data[@"draft"] length] && ![data[@"message"] length];
    if(open){
        preparePanel(_panel,@"chat");
        if(empty && [(PetalBackdrop *)_panel.contentView compose]){
            [_inputFrame setFrameSize:NSMakeSize(_panel.returnAction?237:271,34)];
            [_input setFrameSize:NSMakeSize(NSWidth(_inputFrame.frame)-28,21)];
        }
    }
    if(open || !empty)[self compact:empty];
    if(open){
        _panel.title=[NSString stringWithFormat:@"MoeMate · %@",data[@"title"]];
        [NSApp activateIgnoringOtherApps:YES];[_panel makeKeyAndOrderFront:nil];[_panel makeFirstResponder:_input];
    }
    [self emphasize:NSMakeRange(0,0)];
    _hero.progress=0;_hero.energy=0;_hero.speaker=data[@"title"];
    _hero.waiting=[data[@"draft"] length]>0;
    _hero.needsDisplay=YES;
    _status.stringValue=tr(data[@"message"]);
    if([data[@"queued"] integerValue]>0)_status.stringValue=[_status.stringValue stringByAppendingFormat:@" · %@ %ld",tr(@"Queued"),(long)[data[@"queued"] integerValue]];
    for(NSView *v in _inputFrame.superview.subviews)if([v isKindOfClass:NSButton.class]){
        NSButton *b=(NSButton *)v;
        if([@[@"pause",@"resume",@"retry"] containsObject:b.identifier]){
            b.identifier=[data[@"retryable"] boolValue]?@"retry":[data[@"paused"] boolValue]?@"resume":@"pause";
            NSString *label=[data[@"retryable"] boolValue]?@"Retry":[data[@"paused"] boolValue]?@"Resume":@"Pause";
            b.title=tr(label);b.toolTip=b.title;b.accessibilityLabel=b.title;b.attributedTitle=panelString(b.title,14,.2,72,ivory());
            b.enabled=[data[@"canPause"] boolValue] || [data[@"retryable"] boolValue];
        }
    }
    NSMutableAttributedString *out=[NSMutableAttributedString new];
    NSMutableArray *lines=[data[@"lines"] mutableCopy];
    if([data[@"draft"] length])[lines addObject:data[@"draft"]];
    int i=0;
    NSMutableArray *turns=[NSMutableArray new];
    for(NSString *line in lines){
        NSUInteger start=out.length;BOOL mine=i%2==0;
        NSString *name=i++%2?data[@"title"]:tr(@"You");
        [out appendAttributedString:[[NSAttributedString alloc] initWithString:[name stringByAppendingString:@"\n"]
            attributes:@{NSFontAttributeName:[NSFont boldSystemFontOfSize:13],NSForegroundColorAttributeName:mine?ink(0xa3e4db):gold()}]];
        NSMutableAttributedString *body=[[NSMutableAttributedString alloc] initWithString:[line stringByAppendingString:@"\n\n"]
            attributes:@{NSFontAttributeName:[NSFont systemFontOfSize:largeType?18:15],NSForegroundColorAttributeName:ivory()}];
        NSRegularExpression *md=[NSRegularExpression regularExpressionWithPattern:@"(\\*\\*|\\x60)([^\\n]+?)\\1" options:0 error:NULL];
        for(NSTextCheckingResult *match in [[md matchesInString:body.string options:0 range:NSMakeRange(0,body.length)] reverseObjectEnumerator]){
            NSRange content=[match rangeAtIndex:2];
            NSFont *font=[match rangeAtIndex:1].length==1?[NSFont monospacedSystemFontOfSize:14 weight:0]:[NSFont boldSystemFontOfSize:16];
            [body replaceCharactersInRange:match.range withAttributedString:[[NSAttributedString alloc] initWithString:[body.string substringWithRange:content]
                attributes:@{NSFontAttributeName:font,NSForegroundColorAttributeName:ivory()}]];
        }
        _plainReply=body.length==line.length+2;
        [out appendAttributedString:body];
        NSRange range=NSMakeRange(start,out.length-start);
        NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];
        style.alignment=mine?NSTextAlignmentRight:NSTextAlignmentLeft;
        style.headIndent=style.firstLineHeadIndent=mine?78:0;style.tailIndent=mine?0:-78;style.lineSpacing=3;
        [out addAttribute:NSParagraphStyleAttributeName value:style range:range];
        [out addAttribute:NSFontAttributeName value:roundFont(21,NSFontWeightRegular) range:NSMakeRange(out.length-1,1)];
        [turns addObject:[NSValue valueWithRange:NSMakeRange(start,range.length-2)]];
    }
    if(![_history.string isEqualToString:out.string] || ![_history.turns isEqual:turns]){
        [_history finishReveal];
        _history.turns=turns;
        [_history.textStorage setAttributedString:out];
        [_history.layoutManager ensureLayoutForTextContainer:_history.textContainer];
        [_history scrollRangeToVisible:NSMakeRange(out.length,0)];
        if(!open && turns.count && turns.count%2==0 && !_hero.waiting && ![data[@"message"] isEqual:@"Speaking…"]){
            [_hero animateReply];[_history revealReply];
        }
        _history.needsDisplay=YES;
    }
}
@end
static MMConversation *chatPanel;
#include "DialogueSettings.h"
int MMStageSpeech(float progress,float energy,int start,int length){
    __block int visible=0;
    mainCall(^{
        Spotlight *hero=chatPanel.hero;
        if(!chatPanel.panel.visible || !canAnimate())return;
        SpeechCards *history=chatPanel.history;
        if(length>0 && history.turns.count && history.turns.count%2==0){
            [history finishReveal];
            NSRange turn=history.turns.lastObject.rangeValue;
            NSRange newline=[history.string rangeOfString:@"\n" options:0 range:turn];
            if(chatPanel.plainReply && newline.length && NSMaxRange(newline)+start+length<=NSMaxRange(turn))
                [chatPanel emphasize:NSMakeRange(NSMaxRange(newline)+start,length)];
        }
        hero.progress=MIN(1,MAX(0,progress));hero.energy=energy;hero.needsDisplay=YES;
        visible=1;
    });
    return visible;
}
void MMLivePortrait(const unsigned char *rgba,int side){
    if(!rgba || side!=288)return;
    mainCall(^{
        if(!chatPanel.panel.visible)return;
        NSBitmapImageRep *rep=[[NSBitmapImageRep alloc] initWithBitmapDataPlanes:NULL pixelsWide:side pixelsHigh:side
            bitsPerSample:8 samplesPerPixel:4 hasAlpha:YES isPlanar:NO colorSpaceName:NSDeviceRGBColorSpace
            bitmapFormat:NSBitmapFormatAlphaNonpremultiplied bytesPerRow:side*4 bitsPerPixel:32];
        if(!rep.bitmapData)return;
        for(int y=0;y<side;y++)memcpy(rep.bitmapData+y*side*4,rgba+(side-1-y)*side*4,side*4);
        portraitArt=[[NSImage alloc] initWithSize:NSMakeSize(side,side)];[portraitArt addRepresentation:rep];
        chatPanel.hero.needsDisplay=YES;
    });
}
void MMIllustration(const unsigned char *bytes,int size){
    mainCall(^{
        portraitArt=bytes && size>0?[[NSImage alloc] initWithData:[NSData dataWithBytes:bytes length:size]]:nil;
        wheel.garden.needsDisplay=YES;chatPanel.hero.needsDisplay=YES;
        chatPanel.hero.progress=0;chatPanel.hero.energy=0;
    });
}
// Mode 0 updates conversation content, 1 opens chat, 2 opens preferences.
// Saving or reporting an error never raises the conversation window.
void MMChat(const char *json,int mode){
    mainCall(^{
        if(mode<0){
            [chatPanel.history finishReveal];chatPanel.hero.waiting=NO;
            chatPanel.panel.delegate=nil;[chatPanel.panel close];chatPanel=nil;
            dialogueSettings.panel.delegate=nil;[dialogueSettings.panel close];dialogueSettings=nil;
            return;
        }
        NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:NULL];
        if(mode>=2){
            if(mode==2 && !dialogueSettings)dialogueSettings=[DialogueSettings new];
            [dialogueSettings update:data mode:mode];
            return;
        }
        if(mode==1){
            if(!chatPanel)chatPanel=[MMConversation new];
            if(dialogueSettings.panel.visible){dialogueSettings.resumeChat=NO;[dialogueSettings.panel close];}
        }
        [chatPanel show:data open:mode==1];
    });
}
