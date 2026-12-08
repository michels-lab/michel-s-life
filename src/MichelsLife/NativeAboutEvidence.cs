using System.Text.Json;

namespace MichelsLife;

// Fixed-purpose synthetic native identity metrics. No user content is retained.
internal static class NativeAboutEvidence
{
    // Non-interpolated raw JavaScript avoids C# interpolation treating the
    // JS block braces as expressions. JSON serialization encodes the selector.
    internal static string HitTestScript(string selector) => """
        (() => {
          const b = document.querySelector(__SELECTOR__);
          if (!b || b.disabled) return null;
          b.scrollIntoView({block:'center',inline:'center',behavior:'instant'});
          const r=b.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2;
          return r.width>0 && r.height>0 && x>=0 && y>=0 && x<innerWidth && y<innerHeight &&
            b.contains(document.elementFromPoint(x,y)) ? {x,y} : null;
        })()
        """.Replace("__SELECTOR__",JsonSerializer.Serialize(selector),StringComparison.Ordinal);

    // Compute real outer window sizes within the current hosted display and
    // the unmodified production window's constraints. Never use emulated
    // viewport metrics or force below the minimum size.
    internal static (int Width,int Height) ChooseWindow(int availableWidth,int availableHeight,
        int minWidth,int minHeight,int maxWidth,int maxHeight,bool compact)
    {
        int w=Math.Min(1500,Math.Min(availableWidth,maxWidth>0?maxWidth:int.MaxValue));
        int h=Math.Min(950,Math.Min(availableHeight,maxHeight>0?maxHeight:int.MaxValue));
        int cw=Math.Max(Math.Max(minWidth,980),Math.Min(1200,w-100));
        int ch=Math.Max(Math.Max(minHeight,580),Math.Min(800,h-100));
        if(w<minWidth||h<minHeight||w-cw<24||h-ch<24)
            throw new InvalidOperationException("Hosted display cannot fit two distinct supported desktop window sizes");
        return compact?(cw,ch):(w,h);
    }

    internal static bool DistinctViewports(int wideWidth,int wideHeight,int compactWidth,int compactHeight) =>
        compactWidth>=640&&compactHeight>=480&&wideWidth-compactWidth>=24&&wideHeight-compactHeight>=24;

    internal const string MetricsScript = """
        (() => {
          const p=document.querySelector('#tab-settings.active [data-v30171-pane=about].active');
          const a=p?.querySelector('.mlvdev-avatar');
          const l=p?.querySelector('.mlvdev-studio-lockup img');
          const b=p?.querySelector('[data-mlv-product-brand=canonical] img');
          const socials=[...(p?.querySelectorAll('.mlvdev-social')||[])];
          const visible=e=>!!(e&&e.getClientRects().length&&getComputedStyle(e).visibility==='visible'&&getComputedStyle(e).display!=='none'&&Number(getComputedStyle(e).opacity)>0);
          const size=e=>({width:e?.naturalWidth||0,height:e?.naturalHeight||0,renderWidth:Math.round(e?.getBoundingClientRect().width||0),renderHeight:Math.round(e?.getBoundingClientRect().height||0)});
          const headerBottom=document.querySelector('#mlvDesktopAppHeader')?.getBoundingClientRect().bottom||0;
          const inViewport=e=>{
            if(!visible(e))return false;
            const r=e.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2;
            return r.width>0&&r.height>0&&x>=0&&x<innerWidth&&y>=headerBottom&&y<innerHeight&&
              e.contains(document.elementFromPoint(x,y));
          };
          return {pane:visible(p),avatar:visible(a)&&a.getAttribute('src')==='assets/michel_duarte_avatar.jpg',
            productInViewport:inViewport(b),portraitInViewport:inViewport(a),
            portrait:size(a),lab:visible(l)&&l.getAttribute('src')==='assets/michels_lab_lockup.png',labSize:size(l),
            product:visible(b)&&b.getAttribute('src')==='assets/michels_life_lockup.svg',productSize:size(b),
            author:!!p?.querySelector('[data-mlv-author-brand=canonical]')&&!!p?.innerText.includes('Michel Duarte'),
            socialCount:socials.length,socialIcons:socials.filter(e=>visible(e)&&visible(e.querySelector('svg.mlvdev-social-icon'))&&!!e.querySelector('strong')?.textContent?.trim()).length,
            viewportWidth:innerWidth,viewportHeight:innerHeight};
        })()
        """;

    internal static bool Accept(JsonElement m)
    {
        if(m.ValueKind!=JsonValueKind.Object) return false;
        bool True(string key)=>m.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.True;
        int Number(JsonElement obj,string key)=>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(key,out var n)&&n.TryGetInt32(out var i)?i:0;
        JsonElement Part(string key)=>m.TryGetProperty(key,out var v)?v:default;
        var p=Part("portrait");var l=Part("labSize");var b=Part("productSize");
        return True("pane")&&True("avatar")&&True("lab")&&True("product")&&True("author")
            &&True("productInViewport")&&True("portraitInViewport")
            &&Number(p,"width")==1440&&Number(p,"height")==1920&&Number(p,"renderWidth")>=170&&Number(p,"renderHeight")>=220
            &&Number(l,"width")>100&&Number(l,"renderWidth")>0
            &&Number(b,"width")>100&&Number(b,"renderWidth")>0
            &&Number(m,"socialCount")==5&&Number(m,"socialIcons")==5
            &&Number(m,"viewportWidth")>=640&&Number(m,"viewportHeight")>=480;
    }
}
