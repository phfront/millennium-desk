namespace Desk;
/// <summary>O que entra em cada página, antes do código do site.</summary>
static class MediaScript {
  /// <summary>Página sempre visível (player não pausa), aviso de toque, teclas do painel e volume por app. Quadros internos falam com a página de cima.</summary>
  public const string Page = """
    (()=>{ if(window.__desk) return; const top=window===window.top, W=window.chrome?.webview;
      const send=k=>{ try{ top?W?.postMessage(k):window.top.postMessage('desk:'+k,'*') }catch{} };
      try{ for(const [k,v] of [['hidden',false],['webkitHidden',false],['visibilityState','visible'],['webkitVisibilityState','visible']]) Object.defineProperty(document,k,{get:()=>v,configurable:true}); document.hasFocus=()=>true;
        const stop=e=>{ if(e.target===window||e.target===document) e.stopImmediatePropagation() }; for(const n of ['visibilitychange','webkitvisibilitychange']) window.addEventListener(n,stop,true); window.addEventListener('blur',stop,true) }catch{}
      let x=0,y=0,t=0,said=0,tapped=0; const o={capture:true,passive:true};
      window.addEventListener('pointerdown',e=>{ x=e.clientX;y=e.clientY;t=Date.now(); if(t-said>1000){said=t;send('touch')} },o);
      window.addEventListener('pointerup',e=>{ const n=Date.now(); if(n-t<450&&Math.hypot(e.clientX-x,e.clientY-y)<12&&n-tapped>400){tapped=n;send('tap')} },o);
      window.addEventListener('keydown',e=>{ if(e.key==='F11'){e.preventDefault();send('f11')} else if(e.key==='Escape'&&!document.fullscreenElement) send('esc') },true);
      let gain=1; const P=HTMLMediaElement.prototype, V=Object.getOwnPropertyDescriptor(P,'volume'), play=P.play, want=new WeakMap(), refs=new Set();
      const track=m=>{ if(want.has(m)) return; want.set(m,V.get.call(m)); refs.add(new WeakRef(m)); if(gain!==1) V.set.call(m,want.get(m)*gain) };
      Object.defineProperty(P,'volume',{configurable:true,enumerable:true,get(){return want.has(this)?want.get(this):V.get.call(this)},set(v){ if(!(v>=0&&v<=1)) return V.set.call(this,v); track(this); want.set(this,+v); V.set.call(this,v*gain) }});
      P.play=function(){ track(this); return play.apply(this,arguments) }; document.addEventListener('playing',e=>{ if(e.target instanceof HTMLMediaElement) track(e.target) },true);
      const all=()=>[...refs].map(r=>r.deref()).filter(Boolean), kids=f=>{ for(let i=0;i<window.length;i++) try{ f(window[i]) }catch{} };
      const big=()=>[...document.querySelectorAll('video')].filter(v=>v.videoWidth).sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];
      const D={ gain(g){ gain=g; for(const m of all()) V.set.call(m,want.get(m)*g); kids(w=>w.postMessage('desk-gain:'+g,'*')) },
        pause(){ for(const m of all()) m.pause(); kids(w=>w.postMessage('desk-pause','*')) },
        play(){ const m=big()??all()[0]; m?.play()?.catch?.(()=>{}); return !!m },
        fill(on){ if(!location.hostname.endsWith('youtube.com')) return; let s=document.getElementById('desk-fill'); if(!s&&on){ s=document.createElement('style'); s.id='desk-fill'; const q='html.desk-fill:has(ytd-watch-flexy:not([hidden])) ';
            s.textContent=q+'#masthead-container,'+q+'#secondary,'+q+'#below,'+q+'ytd-mini-guide-renderer,'+q+'#cinematics-container{display:none!important}'+q+'#movie_player{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;z-index:9999!important;background:#000;border-radius:0!important}'+q+'body{overflow:hidden!important}'; document.documentElement.append(s) }
          document.documentElement.classList.toggle('desk-fill',!!on); setTimeout(()=>window.dispatchEvent(new Event('resize')),60) },
        now(){ return all().find(m=>!m.paused&&!m.ended)??big() },
        skip(s){ const m=D.now(); if(!m||!isFinite(m.duration)&&!m.seekable.length) return false; const end=isFinite(m.duration)?m.duration:m.seekable.end(m.seekable.length-1); m.currentTime=Math.min(Math.max(0,m.currentTime+s),Math.max(0,end-.5)); return true },
        speed(x){ const p=document.getElementById('movie_player'); if(p?.setPlaybackRate){ p.setPlaybackRate(x); return true } const m=D.now(); if(!m) return false; m.playbackRate=x; return true },
        time(){ return Math.floor(big()?.currentTime??0) }, title(){ return (navigator.mediaSession?.metadata?.title??'')+'\n'+document.title } };
      Object.defineProperty(window,'__desk',{value:D});
      window.addEventListener('message',e=>{ const d=e.data; if(typeof d!=='string'||!d.startsWith('desk')) return;
        if(top){ if(d.startsWith('desk:')){ e.stopImmediatePropagation(); const k=d.slice(5); if(k==='hello') e.source?.postMessage('desk-gain:'+gain,'*'); else if(k==='touch'||k==='tap') send(k) } }
        else if(e.source===window.parent){ if(d.startsWith('desk-gain:')){ e.stopImmediatePropagation(); D.gain(Math.min(1,Math.max(0,+d.slice(10)||0))) } else if(d==='desk-pause'){ e.stopImmediatePropagation(); D.pause() } } },true);
      if(!top) send('hello');
    })()
    """;
  /// <summary>Twitch e Netflix: aperta o botão de tela cheia do próprio player. O YouTube usa __desk.fill, que não depende de a janela estar na frente.</summary>
  public const string Fill = """(()=>{ if(document.fullscreenElement) return false; const v=[...document.querySelectorAll('video')].some(v=>v.videoWidth&&v.clientWidth>200); const b=v&&document.querySelector('[data-a-target="player-fullscreen-button"],[data-uia="control-fullscreen-enter"]'); if(!b) return false; b.click(); return true })()""";
  public const string Unfill = "document.fullscreenElement?(document.exitFullscreen(),true):false";
}
