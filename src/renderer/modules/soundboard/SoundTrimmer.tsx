import {
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
  type PointerEvent,
} from "react";
import type { SoundItem } from "../../../shared/contracts";
import { computePeaks, decodeSoundData, getSoundBuffer } from "./soundPeaks";
import { subscribePreview } from "./soundPlayer";

// Recorte do som no editor: a forma de onda do arquivo inteiro com duas alcas (inicio e fim).
// Nao mexe no arquivo; o que sai daqui e so o trecho, em segundos. Tocar em qualquer ponto da
// onda puxa a alca mais perto, para o dedo nao precisar acertar a alca fininha.

const PEAK_COUNT = 140;
/** Menor trecho que da para deixar, em segundos. */
const MIN_LENGTH = 0.1;
/** Passo das setas do teclado (com Shift, 10x). */
const KEY_STEP = 0.05;

const formatSeconds = (value: number) => `${value.toFixed(2).replace(".", ",")} s`;

type Handle = "start" | "end";

export function SoundTrimmer({
  source,
  trimStart,
  trimEnd,
  onChange,
}: {
  /** Arquivo novo escolhido no editor ou o som ja salvo. */
  source: File | SoundItem | null;
  trimStart: number;
  /** null: ate o fim do arquivo. */
  trimEnd: number | null;
  onChange: (trimStart: number, trimEnd: number | null) => void;
}) {
  const [buffer, setBuffer] = useState<AudioBuffer | null>(null);
  const [failed, setFailed] = useState(false);
  const [dragging, setDragging] = useState<Handle | null>(null);
  const [playhead, setPlayhead] = useState<number | null>(null);
  const trackRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    let alive = true;
    setBuffer(null);
    setFailed(false);
    if (!source) return;
    const load =
      source instanceof File
        ? source.arrayBuffer().then(decodeSoundData)
        : getSoundBuffer(source);
    load.then(
      (decoded) => alive && setBuffer(decoded),
      () => alive && setFailed(true),
    );
    return () => {
      alive = false;
    };
  }, [source]);

  // Agulha do "Ouvir": segue o audio de previa enquanto ele toca
  useEffect(() => {
    let frame = 0;
    const unsubscribe = subscribePreview((audio) => {
      cancelAnimationFrame(frame);
      if (!audio) {
        setPlayhead(null);
        return;
      }
      const tick = () => {
        setPlayhead(audio.paused && audio.currentTime === 0 ? null : audio.currentTime);
        frame = requestAnimationFrame(tick);
      };
      tick();
    });
    return () => {
      cancelAnimationFrame(frame);
      unsubscribe();
    };
  }, []);

  const peaks = useMemo(() => (buffer ? computePeaks(buffer, PEAK_COUNT) : null), [buffer]);

  if (!source) return null;
  if (failed) {
    return (
      <div className="sound-trim">
        <span className="sound-trim-label">Recorte</span>
        <p className="muted">Não foi possível ler este áudio para recortar.</p>
      </div>
    );
  }

  const duration = buffer?.duration ?? 0;
  const start = Math.min(trimStart, duration);
  const end = Math.min(trimEnd ?? duration, duration);
  const trimmed = start > 0 || (trimEnd !== null && trimEnd < duration);
  const percent = (value: number) => (duration > 0 ? (value / duration) * 100 : 0);

  const commit = (handle: Handle, value: number) => {
    if (handle === "start") {
      const next = Math.min(Math.max(0, value), end - MIN_LENGTH);
      onChange(Math.max(0, Math.round(next * 1000) / 1000), trimEnd);
    } else {
      const next = Math.max(Math.min(duration, value), start + MIN_LENGTH);
      // Encostado no fim volta a ser "ate o fim": trocar o arquivo depois nao corta nada
      onChange(trimStart, next >= duration - 0.005 ? null : Math.round(next * 1000) / 1000);
    }
  };

  const timeAt = (clientX: number) => {
    const rect = trackRef.current?.getBoundingClientRect();
    if (!rect || rect.width === 0) return 0;
    return ((clientX - rect.left) / rect.width) * duration;
  };

  const beginDrag = (event: PointerEvent<HTMLDivElement>) => {
    if (!buffer || event.button > 0) return;
    const time = timeAt(event.clientX);
    const handle: Handle = Math.abs(time - start) <= Math.abs(time - end) ? "start" : "end";
    event.currentTarget.setPointerCapture(event.pointerId);
    setDragging(handle);
    commit(handle, time);
  };

  const moveDrag = (event: PointerEvent<HTMLDivElement>) => {
    if (dragging) commit(dragging, timeAt(event.clientX));
  };

  const endDrag = (event: PointerEvent<HTMLDivElement>) => {
    if (event.currentTarget.hasPointerCapture(event.pointerId)) {
      event.currentTarget.releasePointerCapture(event.pointerId);
    }
    setDragging(null);
  };

  const nudge = (handle: Handle) => (event: KeyboardEvent<HTMLSpanElement>) => {
    const step = event.shiftKey ? KEY_STEP * 10 : KEY_STEP;
    const current = handle === "start" ? start : end;
    if (event.key === "ArrowLeft" || event.key === "ArrowDown") commit(handle, current - step);
    else if (event.key === "ArrowRight" || event.key === "ArrowUp") commit(handle, current + step);
    else if (event.key === "Home") commit(handle, 0);
    else if (event.key === "End") commit(handle, duration);
    else return;
    event.preventDefault();
  };

  return (
    <div className="sound-trim">
      <div className="sound-trim-heading">
        <span className="sound-trim-label">Recorte</span>
        {trimmed && (
          <button type="button" className="sound-trim-reset" onClick={() => onChange(0, null)}>
            Desfazer recorte
          </button>
        )}
      </div>
      <div
        ref={trackRef}
        className={dragging ? "sound-trim-track dragging" : "sound-trim-track"}
        onPointerDown={beginDrag}
        onPointerMove={moveDrag}
        onPointerUp={endDrag}
        onPointerCancel={endDrag}
      >
        <div className="sound-trim-wave" aria-hidden="true">
          {peaks
            ? peaks.map((peak, index) => {
                const at = ((index + 0.5) / PEAK_COUNT) * duration;
                return (
                  <i
                    key={index}
                    className={at < start || at > end ? "out" : undefined}
                    style={{ height: `${Math.max(4, peak * 100)}%` }}
                  />
                );
              })
            : null}
        </div>
        {!buffer && <span className="sound-trim-loading">Lendo o áudio…</span>}
        {buffer && (
          <>
            <span className="sound-trim-shade" style={{ left: 0, width: `${percent(start)}%` }} />
            <span
              className="sound-trim-shade"
              style={{ left: `${percent(end)}%`, right: 0 }}
            />
            <span
              className="sound-trim-window"
              style={{ left: `${percent(start)}%`, width: `${percent(end - start)}%` }}
            />
            {(["start", "end"] as const).map((handle) => {
              const value = handle === "start" ? start : end;
              return (
                <span
                  key={handle}
                  className={`sound-trim-handle sound-trim-handle--${handle}`}
                  style={{ left: `${percent(value)}%` }}
                  role="slider"
                  tabIndex={0}
                  aria-label={handle === "start" ? "Início do recorte" : "Fim do recorte"}
                  aria-valuemin={0}
                  aria-valuemax={Math.round(duration * 100) / 100}
                  aria-valuenow={Math.round(value * 100) / 100}
                  aria-valuetext={formatSeconds(value)}
                  onKeyDown={nudge(handle)}
                />
              );
            })}
            {playhead !== null && playhead >= start && playhead <= end && (
              <span className="sound-trim-playhead" style={{ left: `${percent(playhead)}%` }} />
            )}
          </>
        )}
      </div>
      {buffer && (
        <div className="sound-trim-times">
          <span>Início {formatSeconds(start)}</span>
          <strong>
            {trimmed
              ? `Trecho ${formatSeconds(end - start)} de ${formatSeconds(duration)}`
              : `Inteiro · ${formatSeconds(duration)}`}
          </strong>
          <span>Fim {formatSeconds(end)}</span>
        </div>
      )}
    </div>
  );
}
