'use strict';

(function (root) {
  const TIMES = { start: { dark: 700, leave: 3700, end: 4900 }, end: { dark: 1900, shots: 3500, leave: 6000, end: 7400 } };
  const VOLUME = 0.2;
  let current = null;

  let parts = null;

  function scene(options) {
    if (parts?.key !== ShturmanScenes.normalize(options).key) parts = ShturmanScenes.build(options);
    return parts;
  }

  function backdrop(holder, options) {
    const { key, time } = ShturmanScenes.normalize(options), first = !holder.dataset.key;
    if (holder.dataset.key === key) return;
    holder.dataset.key = key;
    const draw = () => {
      if (holder.dataset.key !== key) return;
      if (current) {
        setTimeout(draw, 800);
        return;
      }
      ShturmanScenes.flat(options).then(show, () => {
        if (holder.dataset.key === key) delete holder.dataset.key;
      });
    };
    const show = (canvas) => {
      if (holder.dataset.key !== key) return;
      if (current) {
        setTimeout(show, 800, canvas);
        return;
      }
      holder.append(canvas);
      holder.dataset.time = time;
      const settle = () => {
        if (canvas.isConnected) while (holder.firstChild !== canvas) holder.firstChild.remove();
      };
      if (first) settle();
      else canvas.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 1400, easing: 'ease-in-out' }).finished.then(settle, settle);
    };
    if (first) draw();
    else setTimeout(draw, 300);
  }

  const FALL = {
    clear: { every: 14, v: [9, 20], drift: -13, sway: 8, color: '176,180,172', dim: 1 },
    inside: { every: 22, v: [2, 5], drift: -3, sway: 5, color: '190,182,160', dim: 0.7 },
    snow: { every: 5, v: [22, 34], drift: -20, sway: 12, color: '214,221,224', dim: 1.7 },
    rain: { every: 5, v: [900, 500], drift: -150, sway: 0, color: '172,186,194', dim: 1 },
  };

  function particles(canvas, weather) {
    const kind = FALL[weather], rain = weather === 'rain';
    const g = canvas.getContext('2d'), w = canvas.width = innerWidth, h = canvas.height = innerHeight;
    const flakes = [...Array(Math.round(w / kind.every))].map(() => ({
      x: Math.random() * w, y: Math.random() * h, r: rain ? 1 : 0.5 + Math.random() ** 3 * 2.2, v: kind.v[0] + Math.random() * kind.v[1], p: Math.random() * 7,
    }));
    let last = performance.now();
    const frame = (now) => {
      if (!canvas.isConnected) return;
      const dt = Math.min(0.05, (now - last) / 1000);
      last = now;
      g.clearRect(0, 0, w, h);
      for (const f of flakes) {
        f.y += f.v * f.r * dt;
        f.x += (Math.sin(now / 1400 + f.p) * kind.sway + kind.drift) * f.r * dt;
        if (f.y > h) f.y = -4;
        if (f.x < -4) f.x = w + 4;
        g.beginPath();
        if (rain) {
          g.strokeStyle = `rgba(${kind.color},0.2)`;
          g.moveTo(f.x, f.y);
          g.lineTo(f.x - f.v * 0.0045, f.y + f.v * 0.03);
          g.stroke();
          continue;
        }
        g.fillStyle = `rgba(${kind.color},${Math.min(0.8, (0.12 + 0.22 / f.r) * kind.dim)})`;
        g.arc(f.x, f.y, f.r, 0, 7);
        g.fill();
      }
      requestAnimationFrame(frame);
    };
    requestAnimationFrame(frame);
  }

  function sound(ctx, T) {
    const out = ctx.createGain(), t0 = ctx.currentTime, end = t0 + T.end / 1000;
    out.gain.value = VOLUME;
    out.connect(ctx.destination);
    const noise = ctx.createBuffer(1, ctx.sampleRate * 4, ctx.sampleRate), d = noise.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    const source = (at, stop, type, freq, q) => {
      const src = ctx.createBufferSource(), filter = ctx.createBiquadFilter(), gain = ctx.createGain();
      src.buffer = noise;
      src.loop = true;
      filter.type = type;
      filter.frequency.value = freq;
      filter.Q.value = q;
      src.connect(filter).connect(gain).connect(out);
      src.start(at, Math.random() * 3);
      src.stop(stop);
      return { filter, gain };
    };
    const wind = source(t0, end, 'bandpass', 240, 1.4);
    wind.gain.gain.setValueAtTime(0.0001, t0);
    wind.gain.gain.linearRampToValueAtTime(0.32, t0 + T.end * 0.0003);
    wind.gain.gain.linearRampToValueAtTime(0.2, t0 + T.end * 0.00054);
    wind.gain.gain.linearRampToValueAtTime(0.0001, end);
    wind.filter.frequency.linearRampToValueAtTime(430, t0 + T.end * 0.00035);
    wind.filter.frequency.linearRampToValueAtTime(200, end);
    for (const f of [38.5, 41]) {
      const osc = ctx.createOscillator(), gain = ctx.createGain();
      osc.frequency.value = f;
      gain.gain.setValueAtTime(0.0001, t0);
      gain.gain.linearRampToValueAtTime(0.3, t0 + T.end * 0.00019);
      gain.gain.linearRampToValueAtTime(0.0001, end);
      osc.connect(gain).connect(out);
      osc.start(t0);
      osc.stop(end);
    }
    for (const shot of T.shots ? [0, 0.36, 1.05] : []) {
      for (const [echo, volume, freq] of [[0, 0.3, 520], [0.24, 0.13, 340], [0.55, 0.06, 240]]) {
        const at = t0 + T.shots / 1000 + shot + echo, s = source(at, at + 0.9, 'lowpass', freq, 0.5);
        s.gain.gain.setValueAtTime(volume, at);
        s.gain.gain.exponentialRampToValueAtTime(0.0001, at + 0.8);
      }
    }
    return out;
  }

  function play({ kind, view, label, map, time, details, skip, audio, onClosed }) {
    stop();
    const T = TIMES[kind], began = performance.now();
    const el = document.createElement('div');
    el.className = `raid-end re-${kind}`;
    el.innerHTML = `<div class="re-drain"></div><div class="re-scene"></div><canvas class="re-ash"></canvas><div class="re-grain"></div><div class="re-vignette"></div>
      <div class="re-text"><div class="re-label"></div><div class="re-map"></div><div class="re-line"></div><div class="re-time"></div><div class="re-details"></div></div><div class="re-skip"></div>`;
    const part = (name) => el.querySelector(name);
    const s = scene(view);
    for (const name of ['image', 'fogFar', 'fogNear']) {
      s[name].className = `re-layer re-${name}`;
      part('.re-scene').append(s[name]);
    }
    for (const name of ['fogFar', 'fogNear']) s[name].style.opacity = s.fogAlpha;
    part('.re-label').textContent = label;
    part('.re-map').textContent = map;
    part('.re-map').dataset.text = map;
    part('.re-grain').style.backgroundImage = `url(${s.grain})`;
    part('.re-time').textContent = time;
    part('.re-details').textContent = details;
    part('.re-skip').textContent = skip;
    document.body.append(el);
    particles(part('.re-ash'), s.weather);
    let out = null;
    const timers = [], at = (ms, run) => timers.push(setTimeout(run, ms));
    const finish = () => {
      timers.forEach(clearTimeout);
      removeEventListener('keydown', onKey, true);
      el.remove();
      if (current?.el !== el) return;
      current = null;
      onClosed();
    };
    const leave = (ms = 350) => {
      if (el.classList.contains('leaving')) return;
      el.style.setProperty('--leave', `${ms}ms`);
      el.style.setProperty('--hold', ms > 1000 ? '550ms' : '0ms');
      el.classList.add('hit', 'leaving');
      onClosed();
      if (ms < 1000 && out) out.gain.linearRampToValueAtTime(0.0001, audio.currentTime + ms / 1000);
      setTimeout(finish, ms);
    };
    const onKey = (e) => {
      if (e.key !== 'Escape') return;
      e.stopPropagation();
      leave();
    };
    const mute = () => out?.disconnect();
    current = { el, leave, kind, mute };
    parts = null;
    el.onclick = () => leave();
    addEventListener('keydown', onKey, true);
    const listen = () => {
      if (current?.el === el && !el.classList.contains('leaving') && performance.now() - began < 600) out = sound(audio, T);
    };
    if (audio?.state === 'running') listen();
    else audio?.resume().then(listen, () => { });
    at(T.dark, () => {
      el.classList.add('hit');
      onClosed();
    });
    at(T.leave, () => leave(T.end - T.leave));
  }

  function stop(kind) {
    if (!kind || current?.kind === kind) current?.leave();
  }

  function prepare(options) {
    if (!current) scene(options);
  }

  function mute() {
    current?.mute();
  }

  root.ShturmanRaidEnd = { play, stop, mute, backdrop, prepare, playing: (kind) => !!current && (!kind || current.kind === kind) };
})(this);
