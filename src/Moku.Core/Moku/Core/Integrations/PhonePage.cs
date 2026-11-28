using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using Moku.Core.Accessibility;

namespace Moku.Core.Integrations;

public static class PhonePage
{
	private static class Icon
	{
		public static readonly string ArrowDown = Svg("<path d=\"M12 5v14\"/><path d=\"m19 12-7 7-7-7\"/>");

		public static readonly string Plus = Svg("<path d=\"M5 12h14\"/><path d=\"M12 5v14\"/>");

		public static readonly string Check = Svg("<path d=\"M20 6 9 17l-5-5\"/>");

		private static string Svg(string body)
		{
			return "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\">" + body + "</svg>";
		}
	}

	public const int MaxClips = 5;

	private const int ClipPreviewChars = 320;

	private const string DefaultAccent = "#0A84FF";

	private static readonly Lazy<string> FontFaces = new Lazy<string>(() => Face("Geist", "geist-latin.woff2") + Face("Geist Mono", "geist-mono-latin.woff2"));

	private const string Css = ":root{--ink:#0c0c0e;--ink-2:#131316;--line:#26262c;--paper:#efede8;--paper-2:#b9b6ae;--muted:#7d7b76;--ok:#30d158;\n--body:\"Geist\",\"Segoe UI Variable Text\",-apple-system,system-ui,sans-serif;--mono:\"Geist Mono\",ui-monospace,\"SF Mono\",Menlo,Consolas,monospace}\n*{box-sizing:border-box}html{-webkit-text-size-adjust:100%;background:var(--ink)}\nbody{margin:0;background:var(--ink);color:var(--paper);font:16px/1.55 var(--body);-webkit-font-smoothing:antialiased}\nmain{max-width:520px;margin:0 auto;padding:max(14px,env(safe-area-inset-top)) 22px max(36px,env(safe-area-inset-bottom))}\nsvg{width:18px;height:18px;flex:none}\n.island{margin:0 auto 36px;width:max-content;max-width:100%;display:flex;align-items:center;gap:10px;height:36px;padding:0 18px 0 14px;border-radius:999px;background:#000;box-shadow:0 0 0 1px #ffffff12,0 20px 40px -20px #000}\n.island b{font:500 12px/1 var(--mono);letter-spacing:.1em;text-transform:uppercase;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}\n.dot{width:7px;height:7px;border-radius:50%;background:var(--ok);flex:none;animation:beat 2.6s ease-in-out infinite}\n@keyframes beat{0%,100%{box-shadow:0 0 0 0 #30d15866}50%{box-shadow:0 0 0 5px #30d15800}}\n.kicker{margin:0 0 12px;font:12px/1 var(--mono);letter-spacing:.22em;text-transform:uppercase;color:var(--muted)}\nh1{margin:0 0 30px;font-size:clamp(34px,10.5vw,46px);line-height:1.02;letter-spacing:-.045em;font-weight:700;overflow-wrap:anywhere}\nh1 span{color:var(--paper-2)}\n.note{display:flex;align-items:center;gap:10px;margin:-14px 0 26px;font:12px/1.4 var(--mono);letter-spacing:.14em;text-transform:uppercase;color:var(--ok)}\nsection{border-top:1px solid var(--line);padding:18px 0 24px}\n.label{display:flex;align-items:baseline;gap:14px;margin:0 0 4px;font:11.5px/1 var(--mono);letter-spacing:.2em;text-transform:uppercase;color:var(--muted)}\n.label b{font-weight:500;color:var(--paper)}.label .end{margin-left:auto}.label a{color:var(--paper-2);text-decoration:none}\n.hint,.empty{margin:10px 0 0;font:12.5px/1.6 var(--mono);color:var(--muted)}.empty{margin-bottom:4px}\n.row{display:grid;grid-template-columns:minmax(0,1fr) auto;column-gap:16px;align-items:center;padding:15px 0;border-bottom:1px solid var(--line);color:inherit;text-decoration:none;-webkit-tap-highlight-color:transparent}\n.row:last-child{border-bottom:0;padding-bottom:4px}\n.name{font-size:17px;font-weight:600;letter-spacing:-.015em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}\n.meta{grid-column:1;margin-top:3px;font:11.5px/1 var(--mono);letter-spacing:.12em;text-transform:uppercase;color:var(--muted)}\n.go{grid-column:2;grid-row:1/span 2;width:42px;height:42px;border-radius:50%;display:grid;place-items:center;box-shadow:inset 0 0 0 1px var(--line);transition:background .2s,color .2s}\n.row:active .go{background:var(--paper);color:var(--ink)}.row.dim .name{color:var(--muted)}\n.btn{display:flex;align-items:center;justify-content:center;gap:10px;width:100%;height:52px;margin:16px 0 0;border:0;border-radius:999px;font:600 16px/1 var(--body);letter-spacing:-.01em;cursor:pointer;-webkit-appearance:none;appearance:none;transition:transform .2s,opacity .2s}\n.btn:active{transform:scale(.985)}.btn:disabled{opacity:.5}\n.paper{background:var(--paper);color:var(--ink)}.accent{background:var(--accent);color:var(--on-accent);margin-top:10px}\n.paper input{position:absolute;width:1px;height:1px;opacity:0}\n.js #up .accent{display:none}.js #up.ready .accent{display:flex}\n.bar{height:2px;margin:14px 0 0;background:var(--line);border-radius:2px;overflow:hidden}.bar i{display:block;height:100%;width:0;background:var(--accent);transition:width .2s}\n.clip{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:16px;align-items:start;padding:15px 0;border-bottom:1px solid var(--line)}\n.clip:last-child{border-bottom:0;padding-bottom:4px}\n.clip p{margin:0;font-size:15px;line-height:1.5;white-space:pre-wrap;overflow-wrap:anywhere;display:-webkit-box;-webkit-line-clamp:4;-webkit-box-orient:vertical;overflow:hidden}\n.copy{height:32px;padding:0 14px;border:0;border-radius:999px;background:transparent;box-shadow:inset 0 0 0 1px var(--line);color:var(--paper);font:500 11px/1 var(--mono);letter-spacing:.16em;text-transform:uppercase;cursor:pointer}\n.copy.done{color:var(--ok);box-shadow:inset 0 0 0 1px #30d15855}\n.src{position:absolute;left:-9999px;width:1px;height:1px;opacity:0}\ntextarea{display:block;width:100%;margin:14px 0 0;min-height:104px;padding:14px 16px;border:0;border-radius:20px;background:var(--ink-2);box-shadow:inset 0 0 0 1px var(--line);color:var(--paper);font:16px/1.5 var(--body);resize:vertical;outline:0}\ntextarea:focus{box-shadow:inset 0 0 0 1px var(--accent)}textarea::placeholder{color:var(--muted)}\nfooter{border-top:1px solid var(--line);padding-top:18px;font:11.5px/1.7 var(--mono);color:var(--muted)}";

	private const string Script = "(function(){\ndocument.documentElement.className+=' js';\nvar form=document.getElementById('up');\nif(form){var input=form.querySelector('input[type=file]'),picked=document.getElementById('picked'),bar=form.querySelector('.bar'),fill=bar.querySelector('i'),btn=form.querySelector('button'),first=picked.textContent;\ninput.addEventListener('change',function(){var n=input.files.length;picked.textContent=n===0?first:n===1?input.files[0].name+' picked':n+' files picked';form.classList.toggle('ready',n>0);});\nform.addEventListener('submit',function(e){if(!window.XMLHttpRequest||!window.FormData||input.files.length===0)return;e.preventDefault();\nvar x=new XMLHttpRequest();x.open('POST',form.getAttribute('action'));bar.hidden=false;btn.disabled=true;btn.textContent='Sending';\nvar t0=Date.now(),last=t0,lastBytes=0,rate=0;\nfunction mb(b){return b>=1073741824?(b/1073741824).toFixed(2)+' GB':b>=1048576?(b/1048576).toFixed(1)+' MB':Math.max(1,Math.round(b/1024))+' KB';}\nfunction left(s){s=Math.ceil(s);return s<60?s+' s left':s<3600?Math.floor(s/60)+' min '+(s%60)+' s left':Math.floor(s/3600)+' h '+Math.floor(s%3600/60)+' min left';}\nx.upload.onprogress=function(ev){if(!ev.lengthComputable)return;var now=Date.now(),share=ev.loaded/ev.total;fill.style.width=(share*100)+'%';\nif(ev.loaded>=ev.total){btn.textContent='Saving on the PC';picked.textContent=mb(ev.total)+' sent in '+left((now-t0)/1000).replace(' left','')+'. Saving on the PC';return;}\nif(now-last<400)return;var r=(ev.loaded-lastBytes)/((now-last)/1000);rate=rate?rate*0.7+r*0.3:r;last=now;lastBytes=ev.loaded;\nbtn.textContent='Sending '+Math.floor(share*100)+'%';\npicked.textContent=mb(ev.loaded)+' of '+mb(ev.total)+' · '+mb(rate)+'/s'+(rate>0?' · '+left((ev.total-ev.loaded)/rate):'');};\nx.onload=function(){document.open();document.write(x.responseText);document.close();};\nx.onerror=function(){btn.disabled=false;btn.textContent='Send to the PC';bar.hidden=true;picked.textContent='Could not send. Is the code still open on the PC?';};\nx.send(new FormData(form));});}\ndocument.addEventListener('click',function(e){var b=e.target.closest?e.target.closest('.copy'):null;if(!b)return;\nvar src=b.parentNode.querySelector('.src'),text=src.value,ok=false;\nfunction done(){b.classList.add('done');b.textContent='Copied';setTimeout(function(){b.classList.remove('done');b.textContent='Copy';},1600);}\nfunction select(){src.focus();src.select();src.setSelectionRange(0,text.length);\ntry{ok=document.execCommand('copy');}catch(e){}src.blur();if(ok)done();else b.textContent='Hold the text';}\nif(navigator.clipboard&&window.isSecureContext){navigator.clipboard.writeText(text).then(done,select);return;}\nselect();});\nvar box=document.getElementById('clips');\nif(box&&window.fetch&&window.JSON){var last=null,misses=0,closed=false;\nfunction renumber(){var n=0;document.querySelectorAll('main>section').forEach(function(s){if(s.hidden)return;var l=s.querySelector('.label>span');if(l){n++;l.textContent=(n<10?'0':'')+n;}});}\nfunction draw(list){box.querySelectorAll('.clip').forEach(function(c){c.remove();});\nlist.forEach(function(text){var c=document.createElement('div'),p=document.createElement('p'),b=document.createElement('button'),src=document.createElement('textarea');\nc.className='clip';p.textContent=text.length>320?text.slice(0,320)+'…':text;b.type='button';b.className='copy';b.textContent='Copy';\nsrc.className='src';src.setAttribute('aria-hidden','true');src.tabIndex=-1;src.value=text;c.appendChild(p);c.appendChild(b);c.appendChild(src);box.appendChild(c);});\nbox.hidden=list.length===0;renumber();}\nfunction next(){if(!closed)setTimeout(ask,misses>3?6000:2000);}\nfunction ask(){if(document.hidden){next();return;}\nfetch('clips',{cache:'no-store'}).then(function(r){if(r.status===404){closed=true;return null;}return r.ok?r.text():null;})\n.then(function(t){misses=0;if(typeof t==='string'&&t!==last){last=t;try{draw(JSON.parse(t));}catch(e){}}next();})\n.catch(function(){misses++;next();});}\nnext();}\n})();";

	public static string Html(IReadOnlyList<PhoneFile> files, string message = "", PhonePageExtras? extras = null)
	{
		if ((object)extras == null)
		{
			extras = PhonePageExtras.None;
		}
		string text = (IsHexColour(extras.AccentHex) ? extras.AccentHex : "#0A84FF");
		StringBuilder stringBuilder = new StringBuilder(98304);
		stringBuilder.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">").Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1,viewport-fit=cover\">").Append("<meta name=\"theme-color\" content=\"#0c0c0e\"><title>Moku</title><style>")
			.Append(FontFaces.Value)
			.Append(":root{--accent:")
			.Append(text)
			.Append(";--on-accent:")
			.Append(OnAccent(text))
			.Append('}')
			.Append(":root{--ink:#0c0c0e;--ink-2:#131316;--line:#26262c;--paper:#efede8;--paper-2:#b9b6ae;--muted:#7d7b76;--ok:#30d158;\n--body:\"Geist\",\"Segoe UI Variable Text\",-apple-system,system-ui,sans-serif;--mono:\"Geist Mono\",ui-monospace,\"SF Mono\",Menlo,Consolas,monospace}\n*{box-sizing:border-box}html{-webkit-text-size-adjust:100%;background:var(--ink)}\nbody{margin:0;background:var(--ink);color:var(--paper);font:16px/1.55 var(--body);-webkit-font-smoothing:antialiased}\nmain{max-width:520px;margin:0 auto;padding:max(14px,env(safe-area-inset-top)) 22px max(36px,env(safe-area-inset-bottom))}\nsvg{width:18px;height:18px;flex:none}\n.island{margin:0 auto 36px;width:max-content;max-width:100%;display:flex;align-items:center;gap:10px;height:36px;padding:0 18px 0 14px;border-radius:999px;background:#000;box-shadow:0 0 0 1px #ffffff12,0 20px 40px -20px #000}\n.island b{font:500 12px/1 var(--mono);letter-spacing:.1em;text-transform:uppercase;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}\n.dot{width:7px;height:7px;border-radius:50%;background:var(--ok);flex:none;animation:beat 2.6s ease-in-out infinite}\n@keyframes beat{0%,100%{box-shadow:0 0 0 0 #30d15866}50%{box-shadow:0 0 0 5px #30d15800}}\n.kicker{margin:0 0 12px;font:12px/1 var(--mono);letter-spacing:.22em;text-transform:uppercase;color:var(--muted)}\nh1{margin:0 0 30px;font-size:clamp(34px,10.5vw,46px);line-height:1.02;letter-spacing:-.045em;font-weight:700;overflow-wrap:anywhere}\nh1 span{color:var(--paper-2)}\n.note{display:flex;align-items:center;gap:10px;margin:-14px 0 26px;font:12px/1.4 var(--mono);letter-spacing:.14em;text-transform:uppercase;color:var(--ok)}\nsection{border-top:1px solid var(--line);padding:18px 0 24px}\n.label{display:flex;align-items:baseline;gap:14px;margin:0 0 4px;font:11.5px/1 var(--mono);letter-spacing:.2em;text-transform:uppercase;color:var(--muted)}\n.label b{font-weight:500;color:var(--paper)}.label .end{margin-left:auto}.label a{color:var(--paper-2);text-decoration:none}\n.hint,.empty{margin:10px 0 0;font:12.5px/1.6 var(--mono);color:var(--muted)}.empty{margin-bottom:4px}\n.row{display:grid;grid-template-columns:minmax(0,1fr) auto;column-gap:16px;align-items:center;padding:15px 0;border-bottom:1px solid var(--line);color:inherit;text-decoration:none;-webkit-tap-highlight-color:transparent}\n.row:last-child{border-bottom:0;padding-bottom:4px}\n.name{font-size:17px;font-weight:600;letter-spacing:-.015em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}\n.meta{grid-column:1;margin-top:3px;font:11.5px/1 var(--mono);letter-spacing:.12em;text-transform:uppercase;color:var(--muted)}\n.go{grid-column:2;grid-row:1/span 2;width:42px;height:42px;border-radius:50%;display:grid;place-items:center;box-shadow:inset 0 0 0 1px var(--line);transition:background .2s,color .2s}\n.row:active .go{background:var(--paper);color:var(--ink)}.row.dim .name{color:var(--muted)}\n.btn{display:flex;align-items:center;justify-content:center;gap:10px;width:100%;height:52px;margin:16px 0 0;border:0;border-radius:999px;font:600 16px/1 var(--body);letter-spacing:-.01em;cursor:pointer;-webkit-appearance:none;appearance:none;transition:transform .2s,opacity .2s}\n.btn:active{transform:scale(.985)}.btn:disabled{opacity:.5}\n.paper{background:var(--paper);color:var(--ink)}.accent{background:var(--accent);color:var(--on-accent);margin-top:10px}\n.paper input{position:absolute;width:1px;height:1px;opacity:0}\n.js #up .accent{display:none}.js #up.ready .accent{display:flex}\n.bar{height:2px;margin:14px 0 0;background:var(--line);border-radius:2px;overflow:hidden}.bar i{display:block;height:100%;width:0;background:var(--accent);transition:width .2s}\n.clip{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:16px;align-items:start;padding:15px 0;border-bottom:1px solid var(--line)}\n.clip:last-child{border-bottom:0;padding-bottom:4px}\n.clip p{margin:0;font-size:15px;line-height:1.5;white-space:pre-wrap;overflow-wrap:anywhere;display:-webkit-box;-webkit-line-clamp:4;-webkit-box-orient:vertical;overflow:hidden}\n.copy{height:32px;padding:0 14px;border:0;border-radius:999px;background:transparent;box-shadow:inset 0 0 0 1px var(--line);color:var(--paper);font:500 11px/1 var(--mono);letter-spacing:.16em;text-transform:uppercase;cursor:pointer}\n.copy.done{color:var(--ok);box-shadow:inset 0 0 0 1px #30d15855}\n.src{position:absolute;left:-9999px;width:1px;height:1px;opacity:0}\ntextarea{display:block;width:100%;margin:14px 0 0;min-height:104px;padding:14px 16px;border:0;border-radius:20px;background:var(--ink-2);box-shadow:inset 0 0 0 1px var(--line);color:var(--paper);font:16px/1.5 var(--body);resize:vertical;outline:0}\ntextarea:focus{box-shadow:inset 0 0 0 1px var(--accent)}textarea::placeholder{color:var(--muted)}\nfooter{border-top:1px solid var(--line);padding-top:18px;font:11.5px/1.7 var(--mono);color:var(--muted)}")
			.Append("</style></head><body><main>");
		Header(stringBuilder, extras.PcName, message);
		int num = 1;
		Shelf(stringBuilder, files, num++);
		SendToPc(stringBuilder, num++);
		IReadOnlyList<string> readOnlyList = extras.Clips ?? Array.Empty<string>();
		Copied(stringBuilder, readOnlyList, (readOnlyList.Count > 0) ? num++ : num);
		TextToPc(stringBuilder, num);
		stringBuilder.Append("<footer>Straight from your phone to your PC over this Wi-Fi. Nothing goes through the internet. This page stops working when the code closes on the PC.</footer>");
		stringBuilder.Append("</main><script>").Append("(function(){\ndocument.documentElement.className+=' js';\nvar form=document.getElementById('up');\nif(form){var input=form.querySelector('input[type=file]'),picked=document.getElementById('picked'),bar=form.querySelector('.bar'),fill=bar.querySelector('i'),btn=form.querySelector('button'),first=picked.textContent;\ninput.addEventListener('change',function(){var n=input.files.length;picked.textContent=n===0?first:n===1?input.files[0].name+' picked':n+' files picked';form.classList.toggle('ready',n>0);});\nform.addEventListener('submit',function(e){if(!window.XMLHttpRequest||!window.FormData||input.files.length===0)return;e.preventDefault();\nvar x=new XMLHttpRequest();x.open('POST',form.getAttribute('action'));bar.hidden=false;btn.disabled=true;btn.textContent='Sending';\nvar t0=Date.now(),last=t0,lastBytes=0,rate=0;\nfunction mb(b){return b>=1073741824?(b/1073741824).toFixed(2)+' GB':b>=1048576?(b/1048576).toFixed(1)+' MB':Math.max(1,Math.round(b/1024))+' KB';}\nfunction left(s){s=Math.ceil(s);return s<60?s+' s left':s<3600?Math.floor(s/60)+' min '+(s%60)+' s left':Math.floor(s/3600)+' h '+Math.floor(s%3600/60)+' min left';}\nx.upload.onprogress=function(ev){if(!ev.lengthComputable)return;var now=Date.now(),share=ev.loaded/ev.total;fill.style.width=(share*100)+'%';\nif(ev.loaded>=ev.total){btn.textContent='Saving on the PC';picked.textContent=mb(ev.total)+' sent in '+left((now-t0)/1000).replace(' left','')+'. Saving on the PC';return;}\nif(now-last<400)return;var r=(ev.loaded-lastBytes)/((now-last)/1000);rate=rate?rate*0.7+r*0.3:r;last=now;lastBytes=ev.loaded;\nbtn.textContent='Sending '+Math.floor(share*100)+'%';\npicked.textContent=mb(ev.loaded)+' of '+mb(ev.total)+' · '+mb(rate)+'/s'+(rate>0?' · '+left((ev.total-ev.loaded)/rate):'');};\nx.onload=function(){document.open();document.write(x.responseText);document.close();};\nx.onerror=function(){btn.disabled=false;btn.textContent='Send to the PC';bar.hidden=true;picked.textContent='Could not send. Is the code still open on the PC?';};\nx.send(new FormData(form));});}\ndocument.addEventListener('click',function(e){var b=e.target.closest?e.target.closest('.copy'):null;if(!b)return;\nvar src=b.parentNode.querySelector('.src'),text=src.value,ok=false;\nfunction done(){b.classList.add('done');b.textContent='Copied';setTimeout(function(){b.classList.remove('done');b.textContent='Copy';},1600);}\nfunction select(){src.focus();src.select();src.setSelectionRange(0,text.length);\ntry{ok=document.execCommand('copy');}catch(e){}src.blur();if(ok)done();else b.textContent='Hold the text';}\nif(navigator.clipboard&&window.isSecureContext){navigator.clipboard.writeText(text).then(done,select);return;}\nselect();});\nvar box=document.getElementById('clips');\nif(box&&window.fetch&&window.JSON){var last=null,misses=0,closed=false;\nfunction renumber(){var n=0;document.querySelectorAll('main>section').forEach(function(s){if(s.hidden)return;var l=s.querySelector('.label>span');if(l){n++;l.textContent=(n<10?'0':'')+n;}});}\nfunction draw(list){box.querySelectorAll('.clip').forEach(function(c){c.remove();});\nlist.forEach(function(text){var c=document.createElement('div'),p=document.createElement('p'),b=document.createElement('button'),src=document.createElement('textarea');\nc.className='clip';p.textContent=text.length>320?text.slice(0,320)+'…':text;b.type='button';b.className='copy';b.textContent='Copy';\nsrc.className='src';src.setAttribute('aria-hidden','true');src.tabIndex=-1;src.value=text;c.appendChild(p);c.appendChild(b);c.appendChild(src);box.appendChild(c);});\nbox.hidden=list.length===0;renumber();}\nfunction next(){if(!closed)setTimeout(ask,misses>3?6000:2000);}\nfunction ask(){if(document.hidden){next();return;}\nfetch('clips',{cache:'no-store'}).then(function(r){if(r.status===404){closed=true;return null;}return r.ok?r.text():null;})\n.then(function(t){misses=0;if(typeof t==='string'&&t!==last){last=t;try{draw(JSON.parse(t));}catch(e){}}next();})\n.catch(function(){misses++;next();});}\nnext();}\n})();").Append("</script></body></html>");
		return stringBuilder.ToString();
	}

	private static void Header(StringBuilder sb, string pcName, string message)
	{
		string value = ((pcName.Length > 0) ? Escape(pcName) : "your PC");
		sb.Append("<div class=\"island\"><span class=\"dot\" aria-hidden=\"true\"></span><b>").Append(value).Append("</b></div>");
		sb.Append("<p class=\"kicker\">Moku &middot; same Wi-Fi</p>");
		sb.Append("<h1>Swap files with <span>").Append(value).Append("</span>.</h1>");
		if (message.Length > 0)
		{
			sb.Append("<p class=\"note\" role=\"status\">").Append(Icon.Check).Append(Escape(message))
				.Append("</p>");
		}
	}

	private static void Label(StringBuilder sb, int number, string title, string end = "")
	{
		sb.Append("<div class=\"label\"><span>").Append(number.ToString("00")).Append("</span><b>")
			.Append(title)
			.Append("</b>");
		if (end.Length > 0)
		{
			sb.Append("<span class=\"end\">").Append(end).Append("</span>");
		}
		sb.Append("</div>");
	}

	private static void Shelf(StringBuilder sb, IReadOnlyList<PhoneFile> files, int number)
	{
		int num = files.Count((PhoneFile f) => !f.IsDirectory);
		sb.Append("<section>");
		Label(sb, number, "From the PC", "<a href=\"./\">Refresh</a>");
		if (files.Count == 0)
		{
			sb.Append("<p class=\"empty\">Nothing on the shelf right now. Drop files on the island, then refresh.</p>");
		}
		else if (num > 1)
		{
			sb.Append("<p class=\"hint\">").Append(num).Append(" files on the shelf. Tap one to save it.</p>");
		}
		for (int i = 0; i < files.Count; i++)
		{
			PhoneFile phoneFile = files[i];
			if (phoneFile.IsDirectory)
			{
				sb.Append("<div class=\"row dim\"><span class=\"name\">").Append(Escape(phoneFile.Name)).Append("</span><span class=\"meta\">folder, open it on the PC</span></div>");
				continue;
			}
			string text = Path.GetExtension(phoneFile.Name).TrimStart('.');
			sb.Append("<a class=\"row\" href=\"f/").Append(i).Append("\" download=\"")
				.Append(Escape(phoneFile.Name))
				.Append("\"><span class=\"name\">")
				.Append(Escape(phoneFile.Name))
				.Append("</span><span class=\"meta\">");
			int length = text.Length;
			if (length > 0 && length <= 5)
			{
				sb.Append(Escape(text)).Append(" &middot; ");
			}
			sb.Append(Size(phoneFile.Bytes)).Append("</span><span class=\"go\">").Append(Icon.ArrowDown)
				.Append("</span></a>");
		}
		sb.Append("</section>");
	}

	private static void SendToPc(StringBuilder sb, int number)
	{
		sb.Append("<section>");
		Label(sb, number, "To the PC");
		sb.Append("<form id=\"up\" method=\"post\" action=\"upload\" enctype=\"multipart/form-data\">").Append("<label class=\"btn paper\"><input type=\"file\" name=\"files\" multiple>").Append(Icon.Plus)
			.Append("Choose photos or files</label>")
			.Append("<p class=\"hint\" id=\"picked\">They land in Downloads\\Moku and on the island's shelf.</p>")
			.Append("<div class=\"bar\" hidden><i></i></div>")
			.Append("<button type=\"submit\" class=\"btn accent\">Send to the PC</button></form></section>");
	}

	public static string ClipsJson(IReadOnlyList<string>? clips)
	{
		if (clips != null && clips.Count != 0)
		{
			return JsonSerializer.Serialize(clips.Take(5).ToArray());
		}
		return "[]";
	}

	private static void Copied(StringBuilder sb, IReadOnlyList<string> clips, int number)
	{
		sb.Append((clips.Count > 0) ? "<section id=\"clips\">" : "<section id=\"clips\" hidden>");
		Label(sb, number, "Copied on the PC");
		int num = Math.Min(clips.Count, 5);
		for (int i = 0; i < num; i++)
		{
			string text = clips[i];
			string text2 = ((text.Length > 320) ? (text.Substring(0, 320) + "…") : text);
			sb.Append("<div class=\"clip\"><p>").Append(Escape(text2)).Append("</p>")
				.Append("<button type=\"button\" class=\"copy\">Copy</button>")
				.Append("<textarea class=\"src\" aria-hidden=\"true\" tabindex=\"-1\">")
				.Append(Escape(text))
				.Append("</textarea></div>");
		}
		sb.Append("</section>");
	}

	private static void TextToPc(StringBuilder sb, int number)
	{
		sb.Append("<section>");
		Label(sb, number, "Text to the PC");
		sb.Append("<form method=\"post\" action=\"text\"><textarea name=\"text\" placeholder=\"Paste a link or a note. It lands on the PC's clipboard.\" rows=\"3\"></textarea>").Append("<button type=\"submit\" class=\"btn accent\">Send text</button></form></section>");
	}

	private static string OnAccent(string hex)
	{
		return AccentPalette.For(new Rgb(Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16)), AccentPalette.DarkText).Text.ToString();
	}

	private static bool IsHexColour(string value)
	{
		if (value.Length == 7 && value[0] == '#')
		{
			return value.Skip(1).All(Uri.IsHexDigit);
		}
		return false;
	}

	public static string Escape(string text)
	{
		return WebUtility.HtmlEncode(text);
	}

	public static string Size(long bytes)
	{
		if (bytes < 1048576)
		{
			if (bytes < 1024)
			{
				return $"{bytes} B";
			}
			return $"{(double)bytes / 1024.0:0} KB";
		}
		if (bytes < 1073741824)
		{
			return $"{(double)bytes / 1048576.0:0.#} MB";
		}
		return $"{(double)bytes / 1073741824.0:0.##} GB";
	}

	private static string Face(string family, string file)
	{
		using Stream stream = typeof(PhonePage).Assembly.GetManifestResourceStream("Moku.Core.Fonts." + file);
		if (stream == null)
		{
			return "";
		}
		using MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		return "@font-face{font-family:\"" + family + "\";src:url(data:font/woff2;base64," + Convert.ToBase64String(memoryStream.ToArray()) + ") format(\"woff2\");font-weight:100 900;font-display:swap}";
	}
}
