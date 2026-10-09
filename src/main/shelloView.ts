import { ipcMain, net, shell, WebContentsView } from "electron";
import {
  captureEmbeddedWebPreview,
  createEmbeddedWebView,
  onEmbeddedViewRaised,
} from "./embeddedWeb";
import { getSettings } from "./settings/store";
import { shelloViewUrl } from "../shared/shello";
import type {
  ShelloState,
  ShelloSurface,
  ViewBounds,
} from "../shared/contracts";

// Shello (Claude Web) no Desk: uma view so, que carrega o Resumo (modo grade) ou o app
// completo (modo gaveta). A gaveta e a aba da borda sao views nativas porque precisam ficar
// por cima da Smart TV, que tambem e nativa (o DOM fica sempre embaixo delas).

type ShelloContext = {
  getMainWindow: () => Electron.BrowserWindow | null;
  onBeforeInputEvent?: (event: Electron.Event, input: Electron.Input) => void;
};

const DRAWER_MIN_WIDTH = 420;
const DRAWER_MAX_WIDTH = 760;
const DRAWER_RATIO = 0.42;
const HANDLE_WIDTH = 34;
const HANDLE_HEIGHT = 112;
const PROBE_MS = 5_000;
const PROBE_TIMEOUT_MS = 3_000;

let context: ShelloContext | null = null;
let view: WebContentsView | null = null;
let handle: WebContentsView | null = null;
let loadedUrl: string | null = null;
let probeTimer: ReturnType<typeof setTimeout> | null = null;
let surface: ShelloSurface = { mode: "grid", bounds: null, visible: false };
let state: ShelloState = { waiting: 0, offline: false, drawerOpen: false };
const attached = new Set<WebContentsView>();

const getParent = () => context?.getMainWindow()?.contentView ?? null;
const baseUrl = () => getSettings().shello.url;
const targetUrl = () =>
  shelloViewUrl(baseUrl(), surface.mode, getSettings().shello.gridView);

const isTrusted = (rawUrl: string) => {
  try {
    return new URL(rawUrl).origin === baseUrl();
  } catch {
    return false;
  }
};

const normalizeBounds = (bounds: ViewBounds): Electron.Rectangle => ({
  x: Math.max(0, Math.round(bounds.x)),
  y: Math.max(0, Math.round(bounds.y)),
  width: Math.max(1, Math.round(bounds.width)),
  height: Math.max(1, Math.round(bounds.height)),
});

const setState = (patch: Partial<ShelloState>) => {
  state = { ...state, ...patch };
  const window = context?.getMainWindow();
  if (window && !window.webContents.isDestroyed()) {
    window.webContents.send("shello:state", state);
  }
  updateHandle();
};

// ---------- view do Shello ----------

const retryNow = () => {
  if (!view || view.webContents.isDestroyed()) return;
  const contents = view.webContents;
  loadedUrl = targetUrl();
  // Mesmo endereco ja aberto: loadURL com o #resumo vira so navegacao de ancora e a pagina
  // (morta com o servidor que caiu) nao recarrega
  if (contents.getURL() === loadedUrl) contents.reload();
  else void contents.loadURL(loadedUrl).catch(() => {});
};

const markOffline = () => {
  if (!state.offline || state.waiting) setState({ offline: true, waiting: 0 });
  apply();
};

// Qualquer resposta HTTP conta como no ar (a raiz e publica); so erro de rede e fora do ar
const serverUp = () =>
  net
    .fetch(`${baseUrl()}/`, {
      method: "HEAD",
      cache: "no-store",
      signal: AbortSignal.timeout(PROBE_TIMEOUT_MS),
    })
    .then(
      () => true,
      () => false,
    );

// Vigia o servidor enquanto a view existe. O did-fail-load so pega a navegacao: com o Shello
// caindo (ou reiniciando) depois da pagina aberta, o modulo ficava escuro para sempre. Caiu:
// aviso de fora do ar. Voltou: carrega a pagina do zero.
const probe = async () => {
  probeTimer = null;
  if (!view || view.webContents.isDestroyed()) return;
  const up = await serverUp();
  if (!view || view.webContents.isDestroyed()) return;
  if (!up && !state.offline) markOffline();
  else if (up && state.offline && !view.webContents.isLoading()) retryNow();
  scheduleProbe();
};

const scheduleProbe = () => {
  if (!probeTimer) probeTimer = setTimeout(() => void probe(), PROBE_MS);
};

const stopProbe = () => {
  if (probeTimer) clearTimeout(probeTimer);
  probeTimer = null;
};

const ensureView = () => {
  if (view && !view.webContents.isDestroyed()) return view;
  loadedUrl = targetUrl();
  const created = createEmbeddedWebView({
    partition: "persist:shello",
    homeUrl: loadedUrl,
    isTrustedNavigation: isTrusted,
    label: "Shello",
    playbackKeepalive: false,
    onBeforeInputEvent: context?.onBeforeInputEvent,
  });
  created.setBackgroundColor("#0f1115");
  const contents = created.webContents;

  // Janela pedida pelo Shello (o botao de painel completo do Resumo) vira o modal; links de
  // fora (docs, PR, preview de porta) abrem no navegador do sistema
  contents.setWindowOpenHandler(({ url }) => {
    if (isTrusted(url)) openModal(url);
    else openExternalLink(url);
    return { action: "deny" };
  });
  // Carga recusada (Shello ainda nao iniciado) ainda dispara dom-ready, da pagina de erro vazia
  // e com a URL do Shello: sem essa marca o modulo achava que tinha voltado e ficava escuro
  let loadFailed = false;
  contents.on("did-start-loading", () => {
    loadFailed = false;
  });
  contents.on("did-fail-load", (_event, errorCode, _description, _url, isMainFrame) => {
    if (!isMainFrame || errorCode === -3) return;
    loadFailed = true;
    markOffline();
  });
  contents.on("dom-ready", () => {
    if (loadFailed || !isTrusted(contents.getURL())) return;
    if (state.offline) {
      setState({ offline: false });
      apply();
    }
  });
  // O Shello poe "(n) Claude Web" no titulo quando ha sessao esperando resposta
  contents.on("page-title-updated", (_event, title) => {
    const match = title.match(/^\((\d+)\)/);
    const waiting = match ? Number(match[1]) : 0;
    if (waiting !== state.waiting) setState({ waiting });
  });

  view = created;
  scheduleProbe();
  return created;
};

const openExternalLink = (url: string) => {
  if (/^https?:\/\//i.test(url) && !isTrusted(url)) void shell.openExternal(url);
};

// ---------- modal: o app completo por cima de tudo ----------
// Aberto pelo Resumo (window.open). Mesma particao, entao ja entra logado. O fundo, a moldura e
// o cabecalho sao uma view nativa (cobre a Smart TV); o app entra numa segunda view, encaixada
// embaixo do cabecalho com os cantos arredondados. Tocar fora ou no x fecha; Esc segue para o
// Shello (interrompe o Claude).

const MODAL_MARGIN = 32;
const MODAL_MAX_WIDTH = 1320;
const MODAL_HEADER = 52;
const MODAL_RADIUS = 14;

let modal: WebContentsView | null = null;
let backdrop: WebContentsView | null = null;
let modalOpen = false;
let modalFrame: Electron.Rectangle | null = null;
const resizeHooked = new WeakSet<Electron.BrowserWindow>();

const BACKDROP_HTML = `<!doctype html><html><head><meta charset="utf-8"><style>
html, body { margin: 0; height: 100%; overflow: hidden; background: rgba(5, 6, 9, .66);
  font-family: "Segoe UI Variable", "Segoe UI", system-ui, sans-serif; }
#panel { position: fixed; box-sizing: border-box; border-radius: ${MODAL_RADIUS}px; overflow: hidden; background: #0f1115;
  border: 1px solid rgba(255, 255, 255, .09); box-shadow: 0 30px 90px rgba(0, 0, 0, .6); }
header { height: ${MODAL_HEADER - 1}px; display: flex; align-items: center; gap: 10px; padding: 0 10px 0 14px;
  background: #151820; border-bottom: 1px solid rgba(255, 255, 255, .07); }
.mark { width: 28px; height: 28px; border-radius: 8px; display: grid; place-items: center; flex: none;
  background: #d97757; color: #1a0f0a; font: 800 12px "Cascadia Code", Consolas, monospace; }
h1 { margin: 0; font-size: 15px; font-weight: 650; color: #e6e8ec; white-space: nowrap; }
h1 small { margin-left: 6px; font-size: 12px; font-weight: 500; color: #8b92a1; }
.sp { flex: 1; }
button { width: 34px; height: 34px; padding: 0; border: 0; border-radius: 9px; cursor: pointer;
  display: grid; place-items: center; background: transparent; color: #aab0bc; }
button:hover { background: rgba(255, 255, 255, .08); color: #e6e8ec; }
button.close:hover { background: rgba(240, 113, 120, .16); color: #f07178; }
svg { width: 18px; height: 18px; fill: none; stroke: currentColor; stroke-width: 1.9; stroke-linecap: round; stroke-linejoin: round; }
.hint { position: fixed; left: 0; right: 0; bottom: 8px; margin: 0; text-align: center; font-size: 12px; color: rgba(230, 232, 236, .45); }
</style></head><body>
<div id="panel"><header>
  <span class="mark">&gt;_</span><h1>Shello<small>Claude Code</small></h1><span class="sp"></span>
  <button id="ext" title="Abrir no navegador" aria-label="Abrir no navegador"><svg viewBox="0 0 24 24"><path d="M14 4h6v6M20 4l-9 9M18 14v4a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4"/></svg></button>
  <button id="x" class="close" title="Fechar" aria-label="Fechar"><svg viewBox="0 0 24 24"><path d="M6 6l12 12M18 6 6 18"/></svg></button>
</header></div>
<p class="hint">Toque fora para fechar</p>
<script>
const send = (kind) => { document.title = kind + " " + Date.now(); };
document.body.addEventListener("click", (event) => { if (!event.target.closest("#panel")) send("close"); });
document.getElementById("x").onclick = () => send("close");
document.getElementById("ext").onclick = () => send("external");
window.setFrame = (x, y, width, height) => {
  Object.assign(document.getElementById("panel").style, { left: x + "px", top: y + "px", width: width + "px", height: height + "px" });
};
</script></body></html>`;

// O painel desenhado no fundo precisa saber onde esta: manda a moldura depois de carregar e a
// cada reposicionamento
const sendFrame = () => {
  if (!backdrop || backdrop.webContents.isDestroyed() || !modalFrame) return;
  const { x, y, width, height } = modalFrame;
  void backdrop.webContents
    .executeJavaScript(`window.setFrame && window.setFrame(${x}, ${y}, ${width}, ${height})`)
    .catch(() => {});
};

const positionModal = () => {
  const window = context?.getMainWindow();
  if (!modalOpen || !window || !modal || !backdrop) return;
  const { width, height } = window.getContentBounds();
  const panelWidth = Math.max(1, Math.min(MODAL_MAX_WIDTH, width - MODAL_MARGIN * 2));
  const panelHeight = Math.max(MODAL_HEADER + 1, height - MODAL_MARGIN * 2);
  modalFrame = {
    x: Math.round((width - panelWidth) / 2),
    y: MODAL_MARGIN,
    width: panelWidth,
    height: panelHeight,
  };
  place(backdrop, { x: 0, y: 0, width, height }, { raise: true });
  sendFrame();
  // 1px para dentro: a borda do painel continua aparecendo em volta do app
  place(
    modal,
    {
      x: modalFrame.x + 1,
      y: modalFrame.y + MODAL_HEADER,
      width: Math.max(1, panelWidth - 2),
      height: Math.max(1, panelHeight - MODAL_HEADER - 1),
    },
    { raise: true },
  );
};

const closeModal = () => {
  modalOpen = false;
  detach(modal);
  detach(backdrop);
};

const openModal = (url: string) => {
  const window = context?.getMainWindow();
  if (!window) return;
  if (!modal || modal.webContents.isDestroyed()) {
    modal = createEmbeddedWebView({
      partition: "persist:shello",
      homeUrl: url,
      isTrustedNavigation: isTrusted,
      label: "Shello (modal)",
      playbackKeepalive: false,
      onBeforeInputEvent: context?.onBeforeInputEvent,
    });
    modal.setBackgroundColor("#0f1115");
    modal.setBorderRadius(MODAL_RADIUS - 1);
    modal.webContents.setWindowOpenHandler(({ url: target }) => {
      openExternalLink(target);
      return { action: "deny" };
    });
  }
  if (!backdrop || backdrop.webContents.isDestroyed()) {
    backdrop = new WebContentsView({
      webPreferences: { sandbox: true, contextIsolation: true, nodeIntegration: false },
    });
    backdrop.setBackgroundColor("#00000000");
    backdrop.webContents.on("page-title-updated", (_event, title) => {
      if (title.startsWith("close ")) closeModal();
      if (title.startsWith("external ")) void shell.openExternal(`${baseUrl()}/`);
    });
    backdrop.webContents.on("did-finish-load", sendFrame);
    backdrop.webContents.on("will-navigate", (event) => event.preventDefault());
    backdrop.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
    void backdrop.webContents
      .loadURL(`data:text/html;charset=utf-8,${encodeURIComponent(BACKDROP_HTML)}`)
      .catch(() => {});
  }
  if (!resizeHooked.has(window)) {
    resizeHooked.add(window);
    window.on("resize", positionModal);
  }
  if (state.drawerOpen) setState({ drawerOpen: false });
  modalOpen = true;
  apply();
  positionModal();
  modal.webContents.focus();
};

const ensureUrl = () => {
  if (!view || view.webContents.isDestroyed()) return;
  const next = targetUrl();
  if (loadedUrl === next) return;
  loadedUrl = next;
  void view.webContents.loadURL(next).catch(() => {});
};

// ---------- aba da gaveta ----------

const HANDLE_HTML = `<!doctype html><html><head><meta charset="utf-8"><style>
html, body { margin: 0; height: 100%; background: transparent; overflow: hidden; }
button { position: absolute; inset: 0; border: 0; border-radius: 12px 0 0 12px; background: #d97757; color: #1a0f0a;
  cursor: pointer; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 8px; padding: 0;
  font: 800 15px "Cascadia Code", Consolas, monospace; }
button:hover { background: #e58a6b; }
.off button { background: #3a3d45; color: #9aa0ab; }
.badge { min-width: 20px; height: 20px; padding: 0 5px; box-sizing: border-box; border-radius: 10px; background: #e5c07b;
  color: #241c05; font: 700 12px/20px system-ui, sans-serif; text-align: center; }
.badge:empty { display: none; }
.arrow { font: 600 13px system-ui, sans-serif; opacity: .75; }
</style></head><body><button id="b" title="Shello"><span>&gt;_</span><span class="badge" id="c"></span><span class="arrow" id="a">&lsaquo;</span></button>
<script>
document.getElementById("b").onclick = () => { document.title = "toggle " + Date.now(); };
window.setState = (waiting, offline, open) => {
  document.getElementById("c").textContent = waiting > 0 ? String(waiting) : "";
  document.getElementById("a").innerHTML = open ? "&rsaquo;" : "&lsaquo;";
  document.body.className = offline ? "off" : "";
  document.getElementById("b").title = offline ? "Shello fora do ar (toque para tentar de novo)" : "Shello";
};
</script></body></html>`;

const updateHandle = () => {
  if (!handle || handle.webContents.isDestroyed()) return;
  void handle.webContents
    .executeJavaScript(
      `window.setState && window.setState(${state.waiting}, ${state.offline}, ${state.drawerOpen})`,
    )
    .catch(() => {});
};

const ensureHandle = () => {
  if (handle && !handle.webContents.isDestroyed()) return handle;
  const created = new WebContentsView({
    webPreferences: { sandbox: true, contextIsolation: true, nodeIntegration: false },
  });
  created.setBackgroundColor("#00000000");
  // O clique troca o titulo da pagina: sem preload nem IPC para uma pagina de um botao so
  created.webContents.on("page-title-updated", (_event, title) => {
    if (!title.startsWith("toggle ")) return;
    if (state.offline) {
      retryNow();
      return;
    }
    setState({ drawerOpen: !state.drawerOpen });
    apply();
  });
  created.webContents.on("will-navigate", (event) => event.preventDefault());
  created.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
  created.webContents.on("did-finish-load", updateHandle);
  void created.webContents
    .loadURL(`data:text/html;charset=utf-8,${encodeURIComponent(HANDLE_HTML)}`)
    .catch(() => {});
  handle = created;
  return created;
};

// ---------- posicionamento ----------

const detach = (target: WebContentsView | null) => {
  if (!target || !attached.has(target)) return;
  const parent = getParent();
  try {
    parent?.removeChildView(target);
  } catch {
    // Ja fora da arvore de views.
  }
  if (!target.webContents.isDestroyed()) target.setVisible(false);
  attached.delete(target);
};

const place = (
  target: WebContentsView,
  bounds: Electron.Rectangle,
  { raise }: { raise: boolean },
) => {
  const parent = getParent();
  if (!parent) return;
  target.setBounds(bounds);
  // addChildView de uma view que ja esta na arvore so a traz para a frente
  if (raise || !attached.has(target)) parent.addChildView(target);
  target.setVisible(true);
  attached.add(target);
};

const apply = () => {
  const { mode, bounds, visible } = surface;
  if (!getParent() || !visible || !bounds || bounds.width < 2 || bounds.height < 2) {
    detach(view);
    detach(handle);
    return;
  }
  const area = normalizeBounds(bounds);
  const current = ensureView();
  ensureUrl();

  if (mode === "grid") {
    detach(handle);
    if (state.offline) detach(current);
    else place(current, area, { raise: false });
    return;
  }

  const width = Math.round(
    Math.min(DRAWER_MAX_WIDTH, Math.max(DRAWER_MIN_WIDTH, area.width * DRAWER_RATIO)),
  );
  const drawer = {
    x: area.x + area.width - width,
    y: area.y,
    width,
    height: area.height,
  };
  const open = state.drawerOpen && !state.offline;
  if (open) place(current, drawer, { raise: true });
  else detach(current);
  place(
    ensureHandle(),
    {
      x: (open ? drawer.x : area.x + area.width) - HANDLE_WIDTH,
      y: area.y + Math.round((area.height - HANDLE_HEIGHT) / 2),
      width: HANDLE_WIDTH,
      height: HANDLE_HEIGHT,
    },
    { raise: true },
  );
  // A aba acabou de subir: o modal aberto volta para cima dela
  if (modalOpen) positionModal();
};

// A Smart TV sobe para a frente quando muda de tamanho: a gaveta (e o modal, acima de tudo)
// voltam para cima dela
const raiseDrawer = () => {
  const parent = getParent();
  if (!parent) return;
  const onTop = [
    ...(surface.mode === "drawer" ? [view, handle] : []),
    ...(modalOpen ? [backdrop, modal] : []),
  ];
  for (const target of onTop) {
    if (target && attached.has(target)) parent.addChildView(target);
  }
};

// ---------- API ----------

let raisedHooked = false;
export const initShello = (shelloContext: ShelloContext) => {
  context = shelloContext;
  if (raisedHooked) return; // janela recriada: o gancho continua valendo
  raisedHooked = true;
  onEmbeddedViewRaised(raiseDrawer);
};

/** Endereco mudou nas configuracoes: recarrega no novo. */
export const syncShelloSettings = () => {
  if (state.offline) retryNow();
  apply();
};

export const disposeShello = () => {
  stopProbe();
  closeModal();
  detach(view);
  detach(handle);
  for (const target of [view, handle, modal, backdrop]) {
    if (target && !target.webContents.isDestroyed()) target.webContents.close();
  }
  view = null;
  handle = null;
  modal = null;
  backdrop = null;
  loadedUrl = null;
  surface = { ...surface, visible: false };
  state = { waiting: 0, offline: false, drawerOpen: false };
};

export const registerShelloIpc = () => {
  ipcMain.handle("shello:sync", (_event, next: ShelloSurface) => {
    const modeChanged = next.mode !== surface.mode;
    surface = next;
    // Gaveta aberta fecha ao trocar de modo ou ao sumir (ajustes, edicao da grade...)
    if ((modeChanged || !next.visible) && state.drawerOpen) {
      setState({ drawerOpen: false });
    }
    apply();
  });

  ipcMain.handle("shello:set-drawer-open", (_event, open: boolean) => {
    if (open === state.drawerOpen) return;
    setState({ drawerOpen: open });
    apply();
  });

  // Fora do ar so recarrega se o servidor ja responde: assim o botao sabe dizer "ainda fora"
  ipcMain.handle("shello:reload", async () => {
    if (!view || view.webContents.isDestroyed()) {
      apply();
      return true;
    }
    if (!state.offline) {
      view.webContents.reload();
      return true;
    }
    if (!(await serverUp())) return false;
    retryNow();
    return true;
  });

  ipcMain.handle("shello:capture-preview", () =>
    view && attached.has(view) ? captureEmbeddedWebPreview(view) : null,
  );

  ipcMain.handle("shello:get-state", () => state);
};
