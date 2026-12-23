using System;
using System.Globalization;
using System.Text;

namespace CardboardXR.Demos.Desktop
{
    // What a web window does to its page, as JavaScript, since nothing can touch the hidden web view;
    // and how typed text becomes an address. Pure, for testing.
    public static class WebActions
    {
        // text as a JavaScript string literal.
        public static string Quote(string text)
        {
            var builder = new StringBuilder("'");
            foreach (var c in text ?? "")
            {
                switch (c)
                {
                    case '\\': builder.Append("\\\\"); break;
                    case '\'': builder.Append("\\'"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '<': builder.Append("\\x3c"); break;
                    default:
                        if (c < ' ' || c == '\u2028' || c == '\u2029')
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(c);
                        break;
                }
            }
            return builder.Append('\'').ToString();
        }

        // A mouse click at a point of the page, in CSS pixels from its top left. It focuses what it
        // lands on if that takes typing, as a real click would.
        public static string Click(int x, int y) =>
            "(function(){var x=" + x.ToString(CultureInfo.InvariantCulture) + ",y=" + y.ToString(CultureInfo.InvariantCulture) + ";" +
            "var e=document.elementFromPoint(x,y);if(!e)return;" +
            "var o={bubbles:true,cancelable:true,composed:true,view:window,clientX:x,clientY:y,screenX:x,screenY:y,button:0,buttons:1};" +
            "function p(n){try{e.dispatchEvent(new PointerEvent(n,Object.assign({pointerId:1,pointerType:'mouse',isPrimary:true},o)));}catch(_){}}" +
            "p('pointerdown');e.dispatchEvent(new MouseEvent('mousedown',o));" +
            "var f=e.closest?e.closest('input,textarea,select,[contenteditable]'):null;" +
            "if(f&&f.focus)f.focus();else if(document.activeElement&&document.activeElement!==document.body&&document.activeElement.blur)document.activeElement.blur();" +
            "p('pointerup');e.dispatchEvent(new MouseEvent('mouseup',o));e.dispatchEvent(new MouseEvent('click',o));})();";

        // Scrolls what's in the middle of the page, or the page, by pixels (down is positive).
        public static string Scroll(int pixels, bool smooth = true) =>
            "(function(){var d=" + pixels.ToString(CultureInfo.InvariantCulture) + ",b='" + (smooth ? "smooth" : "instant") + "';" +
            "var e=document.elementFromPoint(innerWidth/2,innerHeight/2);" +
            "while(e&&e!==document.body&&e!==document.documentElement){var s=getComputedStyle(e).overflowY;" +
            "if((s=='auto'||s=='scroll')&&e.scrollHeight>e.clientHeight+4){e.scrollBy({top:d,behavior:b});return;}e=e.parentElement;}" +
            "window.scrollBy({top:d,behavior:b});})();";

        // Types text into whatever has the page's focus.
        public static string Type(string text) =>
            "(function(t){var e=document.activeElement;if(!e)return;var ok=false;" +
            "try{ok=document.execCommand('insertText',false,t);}catch(_){}" +
            "if(!ok&&('value' in e)){var p=e.tagName=='TEXTAREA'?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;" +
            "Object.getOwnPropertyDescriptor(p,'value').set.call(e,e.value+t);e.dispatchEvent(new Event('input',{bubbles:true}));}})(" + Quote(text) + ");";

        public static string Backspace =>
            "(function(){var e=document.activeElement;if(!e)return;var ok=false;" +
            "try{ok=document.execCommand('delete');}catch(_){}" +
            "if(!ok&&('value' in e)&&e.value.length){var p=e.tagName=='TEXTAREA'?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;" +
            "Object.getOwnPropertyDescriptor(p,'value').set.call(e,e.value.slice(0,-1));e.dispatchEvent(new Event('input',{bubbles:true}));}})();";

        // The return key: the key's events, then the field's form is sent if nothing took the key.
        public static string Enter =>
            "(function(){var e=document.activeElement;if(!e)return;" +
            "var o={key:'Enter',code:'Enter',keyCode:13,which:13,bubbles:true,cancelable:true};" +
            "var ok=e.dispatchEvent(new KeyboardEvent('keydown',o));e.dispatchEvent(new KeyboardEvent('keypress',o));" +
            "e.dispatchEvent(new KeyboardEvent('keyup',o));" +
            "if(ok&&e.form){if(e.form.requestSubmit)e.form.requestSubmit();else e.form.submit();}})();";

        const string k_FindMain =
            "var l=document.getElementsByTagName('video'),m=null,a=0;" +
            "for(var i=0;i<l.length;i++){var s=l[i].offsetWidth*l[i].offsetHeight+(l[i].paused?0:1e9);if(l[i].readyState>0&&s>=a){a=s;m=l[i];}}";

        // Cinema: the page's main video (the one playing, or the largest) fills the whole page.
        public static string Cinema(bool on) =>
            "(function(){" + k_FindMain + "window.__cxrMain=m;window.__cxrFull=" + (on ? "true" : "false") + ";" +
            "if(window.__cxrScan)window.__cxrScan();})();";

        // Plays or pauses the page's main video.
        public static string TogglePlay =>
            "(function(){" + k_FindMain + "if(!m)return;if(m.paused)m.play();else m.pause();})();";

        // On a YouTube results page, opens one of the first playlists listed, at random, once.
        public static string PickPlaylist =>
            "(function(){if(window.__cxrPicked)return;" +
            "var l=[].slice.call(document.querySelectorAll('a[href*=\"/watch\"][href*=\"list=\"]'));" +
            "if(!l.length)return;window.__cxrPicked=1;" +
            "location.href=l[Math.floor(Math.random()*Math.min(l.length,8))].href;})();";

        // Where typed text leads: an address as it is, or a search, on YouTube when that's the site
        // the window is on.
        public static string Address(string typed, string currentUrl)
        {
            var text = (typed ?? "").Trim();
            if (text.Length == 0)
                return null;
            if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return text;
            if (text.IndexOf(' ') < 0 && text.IndexOf('.') > 0 && !text.EndsWith("."))
                return "https://" + text;
            var query = Uri.EscapeDataString(text);
            return IsYouTube(currentUrl)
                ? "https://www.youtube.com/results?search_query=" + query
                : "https://www.google.com/search?q=" + query;
        }

        public static bool IsYouTube(string url) =>
            !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Host.EndsWith("youtube.com", StringComparison.OrdinalIgnoreCase) || uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase));
    }
}
