// A single text storage keeps selection, accessibility and copying across bubbles.
@interface SpeechCards : NSTextView
@property(nonatomic) BOOL reviewing;
@property(nonatomic,copy) NSArray<NSValue *> *turns;
@property(nonatomic,strong) NSTimer *reveal;
@property(nonatomic) NSRange hiddenText;
-(void)finishReveal;
-(void)revealReply;
@end
@implementation SpeechCards
-(void)finishReveal{
    [_reveal invalidate];_reveal=nil;
    if(_hiddenText.length && NSMaxRange(_hiddenText)<=self.string.length)
        [self.layoutManager removeTemporaryAttribute:NSForegroundColorAttributeName forCharacterRange:_hiddenText];
    _hiddenText=NSMakeRange(0,0);
}
-(void)mouseDown:(NSEvent *)event{[self finishReveal];[super mouseDown:event];}
-(void)revealReply{
    if(!canAnimate())return;
    NSRange turn=_turns.lastObject.rangeValue;
    NSRange line=[self.string rangeOfString:@"\n" options:0 range:turn];
    if(!line.length)return;
    _hiddenText=NSMakeRange(NSMaxRange(line),NSMaxRange(turn)-NSMaxRange(line));
    if(!_hiddenText.length || _hiddenText.length>512){_hiddenText=NSMakeRange(0,0);return;}
    [self.layoutManager addTemporaryAttribute:NSForegroundColorAttributeName value:NSColor.clearColor forCharacterRange:_hiddenText];
    __weak SpeechCards *weakSelf=self;
    NSUInteger stride=MAX(1,(_hiddenText.length+35)/36);
    _reveal=[NSTimer scheduledTimerWithTimeInterval:.027 repeats:YES block:^(NSTimer *timer){
        SpeechCards *view=weakSelf;
        if(!view){[timer invalidate];return;}
        eventSounds|=32;
        NSRange remaining=view.hiddenText;
        NSRange next=[view.string rangeOfComposedCharacterSequencesForRange:NSMakeRange(remaining.location,MIN(stride,remaining.length))];
        [view.layoutManager removeTemporaryAttribute:NSForegroundColorAttributeName forCharacterRange:next];
        if(NSMaxRange(next)>=NSMaxRange(remaining)){[view finishReveal];return;}
        view.hiddenText=NSMakeRange(NSMaxRange(next),NSMaxRange(remaining)-NSMaxRange(next));
    }];
}
-(void)drawRect:(NSRect)dirty {
    if(!_turns.count){
        caption(tr(@"Message"),NSMakeRect(32,NSMidY(self.bounds)-16,NSWidth(self.bounds)-64,35),17,gold(),NSTextAlignmentCenter);
    }
    NSLayoutManager *layout=self.layoutManager;
    NSInteger i=0;
    for(NSValue *value in _turns){
        BOOL mine=i++%2==0;
        NSRange chars=value.rangeValue;
        if(!chars.length || NSMaxRange(chars)>self.string.length)continue;
        NSRange glyphs=[layout glyphRangeForCharacterRange:chars actualCharacterRange:NULL];
        NSRect text=[layout boundingRectForGlyphRange:glyphs inTextContainer:self.textContainer];
        text=NSOffsetRect(text,self.textContainerOrigin.x,self.textContainerOrigin.y);
        // Line-fragment bounds include the entire paragraph when right aligned.
        // Measure the actual attributed runs and reserve the wrap width for long lines.
        NSMutableAttributedString *measure=[[self.textStorage attributedSubstringFromRange:chars] mutableCopy];
        [measure removeAttribute:NSParagraphStyleAttributeName range:NSMakeRange(0,measure.length)];
        CGFloat span=MIN(ceil(measure.size.width)+38,NSWidth(self.bounds)-136);
        NSRect r=NSInsetRect(text,-16,-7);
        r.size.width=MAX(86,span);
        CGFloat edge=mine?NSWidth(self.bounds)-18:18;
        if(mine)r.origin.x=edge-NSWidth(r);else r.origin.x=edge;
        if(!NSIntersectsRect(r,dirty))continue;
        if(!mine && !_reviewing)continue;
        NSColor *fill=mine?ink(0x30505e):ink(0x354666);
        pill(r,13,fill);starLine(r,13,[rim() colorWithAlphaComponent:.35]);
        CGFloat y=NSMinY(r)+19;
        NSBezierPath *tail=[NSBezierPath bezierPath];[tail moveToPoint:NSMakePoint(edge,y)];
        [tail lineToPoint:NSMakePoint(edge+(mine?11:-11),y-6)];
        [tail lineToPoint:NSMakePoint(edge,y+10)];[tail closePath];[fill setFill];[tail fill];
    }
    [super drawRect:dirty];
}
@end
