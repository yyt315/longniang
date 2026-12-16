using System;
using System.Windows;
using System.Windows.Media;

namespace Bailu {
    // The seven original portraits still come from the resource host. The new
    // faces are small antialiased overrides in each neutral illustration's native
    // coordinates, so no altered/duplicate image files are needed on disk.
    internal static class Expressions {
        internal static bool Extra(Mood m){return m==Mood.Wink || m==Mood.Squint || m==Mood.Yawn;}
        internal static Mood SpriteMood(Mood m){return Extra(m)?Mood.Calm:m;}
        internal static Mood Fallback(Mood m){return m==Mood.Yawn?Mood.Sleep:m==Mood.Squint?Mood.Happy:m==Mood.Wink?Mood.Shy:m;}
        static Brush Ink(string s){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+s));b.Freeze();return b;}
        static Geometry Shape(string s){var g=Geometry.Parse(s);g.Freeze();return g;}
        static Brush Gradient(string a,string b,string end){
            var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.12,1)};
            g.GradientStops.Add(new GradientStop(((SolidColorBrush)Ink(a)).Color,0));g.GradientStops.Add(new GradientStop(((SolidColorBrush)Ink(b)).Color,.63));
            g.GradientStops.Add(new GradientStop(((SolidColorBrush)Ink(end)).Color,1));g.Freeze();return g;
        }
        static Pen Line(string color,double width){var p=new Pen(Ink(color),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};p.Freeze();return p;}
        sealed class Eye {
            readonly Geometry mask,closed,sleep;
            internal Eye(string m,string c,string s){mask=Shape(m);closed=Shape(c);sleep=Shape(s);}
            internal void Draw(DrawingContext c,Brush skin,Brush lash,Mood mood){c.DrawGeometry(skin,null,mask);c.DrawGeometry(lash,null,mood==Mood.Yawn?sleep:closed);}
        }
        sealed class Face {
            internal readonly Eye Left,Right;
            internal readonly Brush Skin,Lash,MouthSkin;
            internal readonly Pen Outline;
            internal readonly Geometry Cover,Smile,Open,Tongue;
            internal Face(Eye left,Eye right,Brush skin,string lash,string mouthSkin,double thickness,string cover,string smile,string open,string tongue){
                Left=left;Right=right;Skin=skin;Lash=Ink(lash);MouthSkin=Ink(mouthSkin);Outline=Line(lash,thickness);
                Cover=Shape(cover);Smile=Shape(smile);Open=Shape(open);Tongue=Shape(tongue);
            }
        }
        static readonly Face Dragon=new Face(
            new Eye("M123 199 Q126 198 131 194 L129 192 L136 192 Q141 188 147 188 L150 191 L151 190 L151 188 Q162 187 170 197 Q173 204 170 211 Q168 219 157 220 Q145 220 139 213 Q129 213 123 199Z",
                "M129 205 Q146 191 167 202 Q154 195 140 202 L133 208 L129 208Z","M131 203 Q148 215 165 201 Q159 211 148 211 Q136 211 131 203Z"),
            new Eye("M206 198 Q210 190 219 187 L228 185 L230 187 L232 183 Q243 184 249 190 L256 193 Q251 207 244 212 Q235 220 222 218 Q209 218 206 208 Z",
                "M210 201 Q227 188 249 199 L247 203 Q227 193 210 204Z","M211 201 Q226 212 247 199 Q239 209 228 209 Q219 209 211 201Z"),
            Gradient("F6E1E0","FCF0ED","F9DEDD"),"583E50","FEF3F1",1.25,
            "M178 226 Q191 222 207 226 L207 238 Q193 242 177 237Z","M183 230 Q192 237 202 229",
            "M183 231 C184 223 199 222 203 230 C208 243 182 244 183 231Z","M185 235 Q194 230 201 235 Q199 240 193 240 Q187 240 185 235Z");
        static readonly Face Maid=new Face(
            new Eye("M238 490 Q244 474 250 467 Q260 455 274 448 L280 447 L278 441 L286 446 Q294 439 303 442 L300 435 Q309 439 317 444 Q335 453 344 477 Q350 488 348 504 Q346 524 331 533 Q308 545 286 534 Q258 529 247 511Z",
                "M247 500 Q283 464 338 490 Q297 478 270 495 L249 510Z","M247 499 Q289 528 335 491 Q318 516 290 517 Q265 516 247 499Z"),
            new Eye("M443 475 Q454 449 472 444 Q489 437 497 441 L509 436 L507 442 Q522 440 533 450 Q555 465 560 486 Q553 514 533 527 Q518 537 500 536 Q477 535 463 520 Q446 505 443 475Z",
                "M449 492 Q487 462 553 487 L548 496 Q497 476 449 495Z","M452 492 Q493 522 550 487 Q525 514 497 516 Q473 513 452 492Z"),
            Gradient("F8E6D8","FFF1E6","FBE4DC"),"45313C","FEF3EA",3.5,
            "M365 542 Q405 529 441 539 L445 585 Q409 602 365 585Z","M374 552 Q400 572 431 550",
            "M372 551 C371 532 420 528 432 547 C450 587 373 594 372 551Z","M378 565 Q402 551 430 563 Q425 579 403 582 Q384 580 378 565Z");
        static readonly Face Basin=new Face(
            new Eye("M309 440 Q318 426 336 422 L354 419 Q374 421 390 420 Q417 423 432 443 Q441 462 434 487 Q433 503 415 517 Q406 525 384 526 Q360 525 346 508 Q325 489 309 440Z",
                "M320 468 Q350 439 425 459 Q371 450 334 474 L320 478Z","M321 463 Q369 494 426 458 Q407 485 370 485 Q341 482 321 463Z"),
            new Eye("M548 443 Q555 425 575 421 Q597 411 624 416 Q644 415 663 426 L684 441 Q680 476 658 503 Q640 528 615 529 Q589 528 572 514 Q552 491 548 443Z",
                "M555 462 Q598 434 674 461 L668 471 Q606 447 555 466Z","M557 460 Q610 494 672 456 Q649 485 612 488 Q580 486 557 460Z"),
            Gradient("E9CBBE","F7DFD3","F6DED4"),"45313D","F6DED4",3,
            "M464 535 Q497 524 527 535 L526 569 Q501 585 465 569Z","M474 545 Q496 564 521 544",
            "M469 549 C471 533 514 529 524 548 C534 583 470 586 469 549Z","M476 561 Q496 548 520 560 Q516 575 497 576 Q482 573 476 561Z");
        static readonly Brush Inside=Ink("8F4F62"), Tongue=Ink("EF9FAC"), Glint=Ink("D7AE6A");
        static readonly Geometry Sparkle=Shape("M215 93 Q217 104 225 106 Q217 108 215 119 Q213 108 205 106 Q213 104 215 93Z");
        static readonly Pen Puff=Line("AF9CCC",2.1);
        static readonly Geometry Breath=Shape("M202 132 Q209 125 216 131 M206 139 Q216 133 224 138");
        internal static void Draw(DrawingContext c,Mood mood,string look){
            if(!Extra(mood))return;
            Face face=look==Looks.MaidId?Maid:look==Looks.BasinId?Basin:Dragon;
            face.Left.Draw(c,face.Skin,face.Lash,mood);if(mood!=Mood.Wink)face.Right.Draw(c,face.Skin,face.Lash,mood);
            c.DrawGeometry(face.MouthSkin,null,face.Cover);
            if(mood==Mood.Yawn){c.DrawGeometry(Inside,face.Outline,face.Open);c.DrawGeometry(Tongue,null,face.Tongue);}
            else c.DrawGeometry(null,face.Outline,face.Smile);
        }
        internal static void ForUnknownShape(DrawingContext c,Mood mood,double time){
            if(!Extra(mood))return;
            c.PushOpacity(.70+Math.Sin(time*4)*.17);
            if(mood==Mood.Yawn)c.DrawGeometry(null,Puff,Breath);
            else {c.DrawGeometry(Glint,null,Sparkle);if(mood==Mood.Squint){c.PushTransform(new TranslateTransform(-171,25));c.DrawGeometry(Glint,null,Sparkle);c.Pop();}}
            c.Pop();
        }
    }
}
