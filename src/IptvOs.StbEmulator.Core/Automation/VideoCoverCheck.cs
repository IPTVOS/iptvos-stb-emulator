using System.Globalization;
using IptvOs.StbEmulator.Core.Player;

namespace IptvOs.StbEmulator.Core.Automation;

/// <summary>
/// A page script that tells whether anything in the portal page covers the
/// video rectangle. The video is drawn below the page, so it only shows where
/// every element at that point (down to <c>html</c>, whose background fills
/// the whole canvas) is transparent. The script answers an empty string when
/// the video is clear, or names the first element that covers it.
/// </summary>
/// <remarks>
/// It reads computed styles at five points of the rectangle (centre and the
/// middle of each quarter); it does not look at pixels, so it works without a
/// GPU and keeps no picture of the portal. Limits: elements with
/// <c>pointer-events: none</c> are not hit by <c>elementsFromPoint</c>, and
/// iframes count as transparent (their documents may be on another origin).
/// </remarks>
public static class VideoCoverCheck
{
    public static readonly (double X, double Y)[] SamplePoints =
    [
        (0.5, 0.5), (0.25, 0.25), (0.75, 0.25), (0.25, 0.75), (0.75, 0.75),
    ];

    /// <summary>The script for a video at <paramref name="video"/> (fractions of the box screen).</summary>
    public static string Script(VideoRect video)
    {
        var points = string.Join(",", SamplePoints.Select(p =>
            "[" + Num(video.X + (p.X * video.Width)) + "," + Num(video.Y + (p.Y * video.Height)) + "]"));
        return "(function(){" +
            "var pts=[" + points + "],w=window.innerWidth,h=window.innerHeight;" +
            "function alpha(c){if(!c||c==='transparent')return 0;var m=/rgba?\\(([^)]*)\\)/.exec(c);if(!m)return 1;var p=m[1].split(/[\\s,\\/]+/).filter(Boolean);if(p.length<4)return 1;var a=p[3];return a.indexOf('%')>0?parseFloat(a)/100:parseFloat(a);}" +
            "function covers(el){var s=getComputedStyle(el);if(s.display==='none'||s.visibility==='hidden'||parseFloat(s.opacity)===0)return '';" +
            "if(alpha(s.backgroundColor)>0)return 'background '+s.backgroundColor;" +
            "if(s.backgroundImage&&s.backgroundImage!=='none')return 'background image';" +
            "var t=el.tagName;if(t==='IMG'||t==='VIDEO'||t==='CANVAS'||t==='OBJECT'||t==='EMBED')return t.toLowerCase()+' element';return '';}" +
            "function name(el){var n=el.tagName.toLowerCase();if(el.id)n+='#'+el.id;var c=typeof el.className==='string'?el.className.trim():'';if(c)n+='.'+c.split(/\\s+/).join('.');return n;}" +
            "for(var i=0;i<pts.length;i++){var x=pts[i][0]*w,y=pts[i][1]*h;" +
            "var els=document.elementsFromPoint(Math.min(w-1,x),Math.min(h-1,y));" +
            "if(els.indexOf(document.documentElement)<0)els.push(document.documentElement);" +
            "for(var j=0;j<els.length;j++){var r=covers(els[j]);if(r)return name(els[j])+' at '+Math.round(x)+','+Math.round(y)+': '+r;}}" +
            "return '';})()";
    }

    private static string Num(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}
