#import <CoreText/CoreText.h>
// Use platform typography; no external font installation or bundled font data.
static NSFont *panelFont(CGFloat size){return [NSFont systemFontOfSize:size weight:NSFontWeightRegular];}
static NSAttributedString *panelString(NSString *value,CGFloat size,CGFloat spacing,CGFloat width,NSColor *color){
    NSAttributedString *line;
    do{
        line=[[NSAttributedString alloc] initWithString:value attributes:@{
            NSFontAttributeName:panelFont(size),NSKernAttributeName:@(spacing),NSForegroundColorAttributeName:color}];
        if(line.size.width<=width || size<=10)break;
        size-=.5;spacing*=.8;
    }while(YES);
    return line;
}
static void panelButtonType(NSButton *button,CGFloat size,CGFloat spacing){
    button.attributedTitle=panelString(button.title,size,spacing,NSWidth(button.frame)-6,plum());
}
static void panelCaption(NSString *text,NSRect box,CGFloat size,CGFloat spacing){
    NSAttributedString *line=panelString(text,size,spacing,NSWidth(box),plum());
    [line drawAtPoint:NSMakePoint(round(NSMidX(box)-line.size.width/2),round(NSMidY(box)-line.size.height/2))];
}
