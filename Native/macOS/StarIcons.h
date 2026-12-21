// Starbell paths in the prototype's flipped 24-unit design space.
static void starIcon(NSInteger tag,NSColor *color){
    NSBezierPath *p=[NSBezierPath bezierPath];
    p.lineCapStyle=NSLineCapStyleRound;p.lineJoinStyle=NSLineJoinStyleRound;p.lineWidth=1.85;
    switch(tag){
        case 7: // gear
            [p moveToPoint:NSMakePoint(10,2)];
            [p lineToPoint:NSMakePoint(14,2)];
            [p lineToPoint:NSMakePoint(15,5)];
            [p lineToPoint:NSMakePoint(17,6)];
            [p lineToPoint:NSMakePoint(20,5)];
            [p lineToPoint:NSMakePoint(22,9)];
            [p lineToPoint:NSMakePoint(19.6,11)];
            [p lineToPoint:NSMakePoint(19.6,13)];
            [p lineToPoint:NSMakePoint(22,15)];
            [p lineToPoint:NSMakePoint(20,19)];
            [p lineToPoint:NSMakePoint(17,18)];
            [p lineToPoint:NSMakePoint(15,19)];
            [p lineToPoint:NSMakePoint(14,22)];
            [p lineToPoint:NSMakePoint(10,22)];
            [p lineToPoint:NSMakePoint(9,19)];
            [p lineToPoint:NSMakePoint(7,18)];
            [p lineToPoint:NSMakePoint(4,19)];
            [p lineToPoint:NSMakePoint(2,15)];
            [p lineToPoint:NSMakePoint(4.4,13)];
            [p lineToPoint:NSMakePoint(4.4,11)];
            [p lineToPoint:NSMakePoint(2,9)];
            [p lineToPoint:NSMakePoint(4,5)];
            [p lineToPoint:NSMakePoint(7,6)];
            [p lineToPoint:NSMakePoint(9,5)];
            [p closePath];
            [p moveToPoint:NSMakePoint(12,8)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(8,8,8,8)];
            break;
        case 8: // face
            [p moveToPoint:NSMakePoint(3,10)];
            [p lineToPoint:NSMakePoint(4,3)];
            [p lineToPoint:NSMakePoint(10,6)];
            [p lineToPoint:NSMakePoint(14,6)];
            [p lineToPoint:NSMakePoint(20,3)];
            [p lineToPoint:NSMakePoint(21,10)];
            [p curveToPoint:NSMakePoint(12,21) controlPoint1:NSMakePoint(23,17.3333) controlPoint2:NSMakePoint(20,21)];
            [p curveToPoint:NSMakePoint(3,10) controlPoint1:NSMakePoint(4,21) controlPoint2:NSMakePoint(1,17.3333)];
            [p closePath];
            [p moveToPoint:NSMakePoint(7,12)];
            [p lineToPoint:NSMakePoint(7,13)];
            [p moveToPoint:NSMakePoint(17,12)];
            [p lineToPoint:NSMakePoint(17,13)];
            [p moveToPoint:NSMakePoint(9,16)];
            [p curveToPoint:NSMakePoint(15,16) controlPoint1:NSMakePoint(11,18) controlPoint2:NSMakePoint(13,18)];
            break;
        case 5: // dance
            [p moveToPoint:NSMakePoint(9,17)];
            [p lineToPoint:NSMakePoint(9,6)];
            [p lineToPoint:NSMakePoint(21,3)];
            [p lineToPoint:NSMakePoint(21,14)];
            [p moveToPoint:NSMakePoint(9,9)];
            [p lineToPoint:NSMakePoint(21,6)];
            [p moveToPoint:NSMakePoint(9,17)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(2,14,7,6)];
            [p moveToPoint:NSMakePoint(21,14)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(14,11,7,6)];
            [p moveToPoint:NSMakePoint(2,7)];
            [p lineToPoint:NSMakePoint(4,6)];
            [p lineToPoint:NSMakePoint(5,3)];
            [p lineToPoint:NSMakePoint(6,6)];
            [p lineToPoint:NSMakePoint(8,7)];
            [p lineToPoint:NSMakePoint(6,8)];
            [p lineToPoint:NSMakePoint(5,11)];
            [p lineToPoint:NSMakePoint(4,8)];
            [p closePath];
            break;
        case 1: // chat
            [p moveToPoint:NSMakePoint(6,18)];
            [p curveToPoint:NSMakePoint(2,11) controlPoint1:NSMakePoint(3.33333,17.3333) controlPoint2:NSMakePoint(2,15)];
            [p curveToPoint:NSMakePoint(12,3) controlPoint1:NSMakePoint(2,5.66667) controlPoint2:NSMakePoint(5.33333,3)];
            [p curveToPoint:NSMakePoint(22,11) controlPoint1:NSMakePoint(18.6667,3) controlPoint2:NSMakePoint(22,5.66667)];
            [p curveToPoint:NSMakePoint(12,19) controlPoint1:NSMakePoint(22,16.3333) controlPoint2:NSMakePoint(18.6667,19)];
            [p lineToPoint:NSMakePoint(11,19)];
            [p lineToPoint:NSMakePoint(5,22)];
            [p closePath];
            [p moveToPoint:NSMakePoint(7,11)];
            [p lineToPoint:NSMakePoint(7.3,11)];
            [p moveToPoint:NSMakePoint(12,11)];
            [p lineToPoint:NSMakePoint(12.3,11)];
            [p moveToPoint:NSMakePoint(17,11)];
            [p lineToPoint:NSMakePoint(17.3,11)];
            break;
        case 9: // bell
            [p moveToPoint:NSMakePoint(10,6)];
            [p curveToPoint:NSMakePoint(5,14) controlPoint1:NSMakePoint(6,6.66667) controlPoint2:NSMakePoint(4.33333,9.33333)];
            [p lineToPoint:NSMakePoint(3,17)];
            [p curveToPoint:NSMakePoint(21,17) controlPoint1:NSMakePoint(9,19) controlPoint2:NSMakePoint(15,19)];
            [p lineToPoint:NSMakePoint(19,14)];
            [p curveToPoint:NSMakePoint(14,6) controlPoint1:NSMakePoint(19.6667,9.33333) controlPoint2:NSMakePoint(18,6.66667)];
            [p moveToPoint:NSMakePoint(10,6)];
            [p lineToPoint:NSMakePoint(10,4)];
            [p curveToPoint:NSMakePoint(14,4) controlPoint1:NSMakePoint(11.3333,2) controlPoint2:NSMakePoint(12.6667,2)];
            [p lineToPoint:NSMakePoint(14,6)];
            [p moveToPoint:NSMakePoint(10,21)];
            [p curveToPoint:NSMakePoint(14,21) controlPoint1:NSMakePoint(11.3333,22.3333) controlPoint2:NSMakePoint(12.6667,22.3333)];
            [p moveToPoint:NSMakePoint(9,12)];
            [p lineToPoint:NSMakePoint(12,9)];
            [p lineToPoint:NSMakePoint(15,12)];
            [p lineToPoint:NSMakePoint(12,15)];
            [p closePath];
            break;
        case 2: // cake
            [p moveToPoint:NSMakePoint(3,20)];
            [p lineToPoint:NSMakePoint(3,11)];
            [p lineToPoint:NSMakePoint(16,8)];
            [p lineToPoint:NSMakePoint(21,12)];
            [p lineToPoint:NSMakePoint(21,20)];
            [p closePath];
            [p moveToPoint:NSMakePoint(3,15)];
            [p curveToPoint:NSMakePoint(9,15) controlPoint1:NSMakePoint(5,13.6667) controlPoint2:NSMakePoint(7,13.6667)];
            [p curveToPoint:NSMakePoint(15,15) controlPoint1:NSMakePoint(11,16.3333) controlPoint2:NSMakePoint(13,16.3333)];
            [p curveToPoint:NSMakePoint(21,15) controlPoint1:NSMakePoint(17,13.6667) controlPoint2:NSMakePoint(19,13.6667)];
            [p moveToPoint:NSMakePoint(8,9)];
            [p curveToPoint:NSMakePoint(10,5) controlPoint1:NSMakePoint(6,5.66667) controlPoint2:NSMakePoint(6.66667,4.33333)];
            [p curveToPoint:NSMakePoint(13,8) controlPoint1:NSMakePoint(12.6667,4.33333) controlPoint2:NSMakePoint(13.6667,5.33333)];
            [p moveToPoint:NSMakePoint(10,5)];
            [p lineToPoint:NSMakePoint(12,2)];
            [p moveToPoint:NSMakePoint(16,8)];
            [p lineToPoint:NSMakePoint(13,6)];
            break;
        case 10: // Character switch
            [p appendBezierPathWithOvalInRect:NSMakeRect(4,3,9,9)];
            [p moveToPoint:NSMakePoint(1.5,21)];[p curveToPoint:NSMakePoint(15.5,21) controlPoint1:NSMakePoint(2,11) controlPoint2:NSMakePoint(15,11)];
            [p moveToPoint:NSMakePoint(16,7)];[p lineToPoint:NSMakePoint(22,7)];
            [p lineToPoint:NSMakePoint(19,4)];
            [p moveToPoint:NSMakePoint(22,13)];[p lineToPoint:NSMakePoint(16,13)];[p lineToPoint:NSMakePoint(19,16)];break;
        case 18: // mini
            [p moveToPoint:NSMakePoint(5,14)];
            [p curveToPoint:NSMakePoint(3,7) controlPoint1:NSMakePoint(1.66667,12.6667) controlPoint2:NSMakePoint(1,10.3333)];
            [p curveToPoint:NSMakePoint(7,6) controlPoint1:NSMakePoint(3.66667,5) controlPoint2:NSMakePoint(5,4.66667)];
            [p curveToPoint:NSMakePoint(17,6) controlPoint1:NSMakePoint(10.3333,3.33333) controlPoint2:NSMakePoint(13.6667,3.33333)];
            [p curveToPoint:NSMakePoint(21,7) controlPoint1:NSMakePoint(19,4.66667) controlPoint2:NSMakePoint(20.3333,5)];
            [p curveToPoint:NSMakePoint(19,14) controlPoint1:NSMakePoint(23,10.3333) controlPoint2:NSMakePoint(22.3333,12.6667)];
            [p moveToPoint:NSMakePoint(5,13)];
            [p curveToPoint:NSMakePoint(10,10) controlPoint1:NSMakePoint(4.33333,10.3333) controlPoint2:NSMakePoint(6,9.33333)];
            [p lineToPoint:NSMakePoint(14,7)];
            [p lineToPoint:NSMakePoint(15,10)];
            [p curveToPoint:NSMakePoint(19,14) controlPoint1:NSMakePoint(18.3333,10.6667) controlPoint2:NSMakePoint(19.6667,12)];
            [p curveToPoint:NSMakePoint(12,19) controlPoint1:NSMakePoint(19,17.3333) controlPoint2:NSMakePoint(16.6667,19)];
            [p curveToPoint:NSMakePoint(5,13) controlPoint1:NSMakePoint(7.33333,19) controlPoint2:NSMakePoint(5,17)];
            [p closePath];
            [p moveToPoint:NSMakePoint(9,13)];
            [p lineToPoint:NSMakePoint(9,14)];
            [p moveToPoint:NSMakePoint(15,13)];
            [p lineToPoint:NSMakePoint(15,14)];
            [p moveToPoint:NSMakePoint(7,21)];
            [p lineToPoint:NSMakePoint(9,19)];
            [p moveToPoint:NSMakePoint(17,21)];
            [p lineToPoint:NSMakePoint(15,19)];
            break;
        case 11: // screen
            [p moveToPoint:NSMakePoint(9,4)];
            [p lineToPoint:NSMakePoint(3,4)];
            [p lineToPoint:NSMakePoint(3,10)];
            [p moveToPoint:NSMakePoint(15,4)];
            [p lineToPoint:NSMakePoint(21,4)];
            [p lineToPoint:NSMakePoint(21,10)];
            [p moveToPoint:NSMakePoint(3,14)];
            [p lineToPoint:NSMakePoint(3,20)];
            [p lineToPoint:NSMakePoint(9,20)];
            [p moveToPoint:NSMakePoint(15,20)];
            [p lineToPoint:NSMakePoint(21,20)];
            [p lineToPoint:NSMakePoint(21,14)];
            [p moveToPoint:NSMakePoint(12,6)];
            [p lineToPoint:NSMakePoint(13.6,10.4)];
            [p lineToPoint:NSMakePoint(18,12)];
            [p lineToPoint:NSMakePoint(13.6,13.6)];
            [p lineToPoint:NSMakePoint(12,18)];
            [p lineToPoint:NSMakePoint(10.4,13.6)];
            [p lineToPoint:NSMakePoint(6,12)];
            [p lineToPoint:NSMakePoint(10.4,10.4)];
            [p closePath];
            break;
        case 13: // game
            [p moveToPoint:NSMakePoint(12,7)];
            [p lineToPoint:NSMakePoint(7,6)];
            [p curveToPoint:NSMakePoint(2,16) controlPoint1:NSMakePoint(4.33333,5.33333) controlPoint2:NSMakePoint(2.66667,8.66667)];
            [p curveToPoint:NSMakePoint(8,16) controlPoint1:NSMakePoint(2,20) controlPoint2:NSMakePoint(4,20)];
            [p lineToPoint:NSMakePoint(16,16)];
            [p curveToPoint:NSMakePoint(22,16) controlPoint1:NSMakePoint(20,20) controlPoint2:NSMakePoint(22,20)];
            [p curveToPoint:NSMakePoint(17,6) controlPoint1:NSMakePoint(21.3333,8.66667) controlPoint2:NSMakePoint(19.6667,5.33333)];
            [p closePath];
            [p moveToPoint:NSMakePoint(5,11)];
            [p lineToPoint:NSMakePoint(10,11)];
            [p moveToPoint:NSMakePoint(7.5,8.5)];
            [p lineToPoint:NSMakePoint(7.5,13.5)];
            [p moveToPoint:NSMakePoint(16,12)];
            [p lineToPoint:NSMakePoint(16.2,12)];
            [p moveToPoint:NSMakePoint(18,10)];
            [p lineToPoint:NSMakePoint(18.2,10)];
            break;
        case 14: // wheel
            [p moveToPoint:NSMakePoint(12,2)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(2,2,20,20)];
            [p moveToPoint:NSMakePoint(12,7)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(7,7,10,10)];
            [p moveToPoint:NSMakePoint(12,2)];
            [p lineToPoint:NSMakePoint(12,7)];
            [p moveToPoint:NSMakePoint(2,12)];
            [p lineToPoint:NSMakePoint(7,12)];
            [p moveToPoint:NSMakePoint(12,17)];
            [p lineToPoint:NSMakePoint(12,22)];
            [p moveToPoint:NSMakePoint(17,12)];
            [p lineToPoint:NSMakePoint(22,12)];
            [p moveToPoint:NSMakePoint(5,5)];
            [p lineToPoint:NSMakePoint(8,8)];
            [p moveToPoint:NSMakePoint(16,16)];
            [p lineToPoint:NSMakePoint(19,19)];
            [p moveToPoint:NSMakePoint(5,19)];
            [p lineToPoint:NSMakePoint(8,16)];
            [p moveToPoint:NSMakePoint(16,8)];
            [p lineToPoint:NSMakePoint(19,5)];
            break;
        case 3:{ // Wardrobe
            const NSPoint outline[]={{8,3},{2,7},{4,12},{7,10},{7,21},{17,21},{17,10},{20,12},{22,7},{16,3}};
            [p moveToPoint:outline[0]];
            for(int i=1;i<10;i++)[p lineToPoint:outline[i]];
            [p curveToPoint:outline[0] controlPoint1:NSMakePoint(15,8) controlPoint2:NSMakePoint(9,8)];
            [p closePath];break;
        }
        case 12: // Leave window
            [p moveToPoint:NSMakePoint(4,4)];[p lineToPoint:NSMakePoint(20,4)];
            [p moveToPoint:NSMakePoint(12,21)];[p lineToPoint:NSMakePoint(12,8)];
            [p moveToPoint:NSMakePoint(6,14)];[p lineToPoint:NSMakePoint(12,8)];[p lineToPoint:NSMakePoint(18,14)];
            break;
        case 15: // Frame budget
            [p moveToPoint:NSMakePoint(4,19)];
            [p curveToPoint:NSMakePoint(20,19) controlPoint1:NSMakePoint(-5,0) controlPoint2:NSMakePoint(29,0)];
            [p closePath];
            [p moveToPoint:NSMakePoint(12,15)];[p lineToPoint:NSMakePoint(17,10)];
            [p moveToPoint:NSMakePoint(6,13)];[p lineToPoint:NSMakePoint(7,13)];
            [p moveToPoint:NSMakePoint(12,8)];[p lineToPoint:NSMakePoint(12,9)];
            break;
        case 16: // Playback library
            [p appendBezierPathWithRoundedRect:NSMakeRect(2,7,20,14) xRadius:3 yRadius:3];
            [p moveToPoint:NSMakePoint(6,3)];[p lineToPoint:NSMakePoint(18,3)];
            [p moveToPoint:NSMakePoint(10,11)];[p lineToPoint:NSMakePoint(15,14)];
            [p lineToPoint:NSMakePoint(10,17)];[p closePath];break;
        case 17: // Stopwatch
            [p appendBezierPathWithOvalInRect:NSMakeRect(3.5,5,17,17)];
            [p moveToPoint:NSMakePoint(10,2)];[p lineToPoint:NSMakePoint(14,2)];
            [p moveToPoint:NSMakePoint(12,2)];[p lineToPoint:NSMakePoint(12,5)];
            [p moveToPoint:NSMakePoint(18,7)];[p lineToPoint:NSMakePoint(20,5)];
            [p moveToPoint:NSMakePoint(12,8.5)];[p lineToPoint:NSMakePoint(12,13.5)];
            [p lineToPoint:NSMakePoint(15,15.5)];break;
        default:return;
    }
    [color setStroke];[p stroke];
}

// The windows use bottom-left AppKit coordinates. The 24-unit symbols are flipped.
static void starTitleIcon(NSInteger command,NSPoint center){
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *pose=[NSAffineTransform transform];
    [pose translateXBy:center.x-12 yBy:center.y+12];[pose scaleXBy:1 yBy:-1];[pose concat];
    starIcon(command,gold());[NSGraphicsContext restoreGraphicsState];
}
