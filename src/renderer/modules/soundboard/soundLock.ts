/**
 * Trava da grade dos Sons, fora do React: o modulo remonta quando o layout muda e a trava
 * nao pode abrir sozinha nisso. null = configuracoes ainda nao carregadas (o App
 * decide ao carregar: trava automatica ligada, o app abre travado).
 */
let locked: boolean | null = null;
const listeners = new Set<() => void>();

export const subscribeSoundLock = (listener: () => void) => {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
};

export const getSoundLocked = () => locked === true;

export const initSoundLock = (startLocked: boolean) => {
  if (locked !== null) return;
  locked = startLocked;
  for (const listener of listeners) listener();
};

export const setSoundLocked = (value: boolean) => {
  if (locked === value) return;
  locked = value;
  for (const listener of listeners) listener();
};
