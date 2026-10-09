import { useEffect, useState } from "react";
import type { SoundItem } from "../../../shared/contracts";
import { getSoundUrl, soundRange, type SoundRange } from "./soundPlayer";

// A forma de onda do botao, tirada do proprio arquivo: decodifica uma vez por arquivo e guarda
// o audio decodificado em memoria (os picos do recorte saem dele). Ler o audio aqui tambem
// aquece o cache do player (o primeiro toque sai sem esperar o IPC).

export const SOUND_PEAK_COUNT = 32;

const buffers = new Map<string, Promise<AudioBuffer>>();

/** Contexto offline: decodifica sem abrir dispositivo de saida. */
export const decodeSoundData = (data: ArrayBuffer) =>
  new OfflineAudioContext(1, 1, 44100).decodeAudioData(data);

/** Picos de 0 a 1 do trecho (o arquivo inteiro sem range). */
export const computePeaks = (
  buffer: AudioBuffer,
  count: number,
  range: SoundRange = { start: 0, end: null },
) => {
  const channels = Array.from({ length: buffer.numberOfChannels }, (_, index) =>
    buffer.getChannelData(index),
  );
  const first = Math.min(buffer.length - 1, Math.floor(range.start * buffer.sampleRate));
  const last = Math.max(
    first + 1,
    Math.min(
      buffer.length,
      Math.floor((range.end ?? buffer.duration) * buffer.sampleRate),
    ),
  );
  const length = last - first;
  const peaks = Array.from({ length: count }, (_, bucket) => {
    const start = first + Math.floor((bucket * length) / count);
    const end = Math.max(start + 1, first + Math.floor(((bucket + 1) * length) / count));
    // Passo para nao varrer todas as amostras de um audio longo
    const step = Math.max(1, Math.floor((end - start) / 2000));
    let sum = 0;
    let samples = 0;
    for (let index = start; index < end; index += step) {
      for (const data of channels) sum += data[index] * data[index];
      samples += channels.length;
    }
    return samples ? Math.sqrt(sum / samples) : 0;
  });
  const loudest = Math.max(...peaks);
  // Raiz para o trecho baixo nao sumir ao lado do pico
  return peaks.map((peak) => (loudest > 0 ? Math.sqrt(peak / loudest) : 0));
};

/** O audio decodificado do som salvo, em cache por arquivo. */
export const getSoundBuffer = (sound: SoundItem) => {
  const key = `${sound.id}:${sound.fileName}`;
  let buffer = buffers.get(key);
  if (!buffer) {
    buffer = getSoundUrl(sound)
      .then((url) => fetch(url))
      .then((response) => response.arrayBuffer())
      .then(decodeSoundData);
    buffer.catch(() => buffers.delete(key));
    buffers.set(key, buffer);
  }
  return buffer;
};

/** Picos de 0 a 1 do trecho recortado; null enquanto carrega ou se o arquivo nao decodificar. */
export const useSoundPeaks = (sound: SoundItem) => {
  const [peaks, setPeaks] = useState<number[] | null>(null);
  useEffect(() => {
    let alive = true;
    setPeaks(null);
    getSoundBuffer(sound).then(
      (buffer) =>
        alive && setPeaks(computePeaks(buffer, SOUND_PEAK_COUNT, soundRange(sound))),
      () => {},
    );
    return () => {
      alive = false;
    };
  }, [sound.id, sound.fileName, sound.trimStart, sound.trimEnd]);
  return peaks;
};
