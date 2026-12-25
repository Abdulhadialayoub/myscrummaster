import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { playSound, SOUNDS, setNotificationPreferenceState, setSoundEnabledState } from './sound';

let started: number[] = [];
let now = 0;

class FakeAudioContext {
  state = 'running';
  destination = {};
  get currentTime() {
    return now;
  }
  createGain() {
    return { gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {} };
  }
  createOscillator() {
    return { type: '', frequency: { setValueAtTime() {} }, connect() {}, start: (at: number) => started.push(at), stop() {} };
  }
}

beforeEach(() => {
  started = [];
  now += 100; // The module keeps one audio context, so earlier sounds must have ended.
  vi.stubGlobal('AudioContext', FakeAudioContext);
});

afterEach(() => vi.unstubAllGlobals());

describe('sounds', () => {
  it('differ in rhythm or direction, not only in pitch', () => {
    const shapes = Object.values(SOUNDS).map(({ notes }) =>
      notes.map(([, frequency, length], i) => `${i ? Math.sign(frequency - notes[i - 1][1]) : ''}${length >= 0.3 ? 'long' : 'short'}`).join(' ')
    );
    expect(new Set(shapes).size).toBe(shapes.length);
  });

  it('play one after the other', () => {
    playSound('task');
    const taskNotes = started.length;
    playSound('additions');
    const [lastStart, , lastLength] = SOUNDS.task.notes[taskNotes - 1];
    expect(started[taskNotes]).toBeGreaterThan(now + lastStart + lastLength);
  });

  it('are dropped in a burst', () => {
    for (let i = 0; i < 100; i++) playSound('message');
    expect(Math.max(...started)).toBeLessThan(now + 3);
  });

  it('follow the switches, except for a test', () => {
    setNotificationPreferenceState('message', false);
    playSound('message');
    expect(started).toHaveLength(0);
    playSound('task');
    expect(started).toHaveLength(SOUNDS.task.notes.length);

    started = [];
    setSoundEnabledState(false);
    playSound('task');
    expect(started).toHaveLength(0);
    playSound('task', true);
    expect(started).toHaveLength(SOUNDS.task.notes.length);
  });
});
