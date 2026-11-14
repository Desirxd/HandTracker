// Студія: MediaPipe Hand Landmarker (2 руки) -> POST /api/studio/analyze -> рамка + фільтр на canvas.
(() => {
    'use strict';

    const root = document.getElementById('studio');
    if (!root) return;

    const MEDIAPIPE_VERSION = '0.10.14';
    const MEDIAPIPE_URL = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${MEDIAPIPE_VERSION}`;
    const MODEL_URL = 'https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task';
    const STABLE_FRAMES = 3;        // щипок має триматися 3 аналізи поспіль
    const SEND_INTERVAL_MS = 80;    // не частіше ~12 запитів/с
    const THUMB_TIP = 4, INDEX_TIP = 8;

    const CONNECTIONS = [
        [0, 1], [1, 2], [2, 3], [3, 4], [0, 5], [5, 6], [6, 7], [7, 8],
        [5, 9], [9, 10], [10, 11], [11, 12], [9, 13], [13, 14], [14, 15], [15, 16],
        [13, 17], [17, 18], [18, 19], [19, 20], [0, 17]
    ];
    const FINGER_NAMES = { Index: 'великий + вказівний', Middle: 'великий + середній', Ring: 'великий + безіменний', Pinky: 'великий + мізинець' };

    const $ = (id) => document.getElementById(id);
    const els = {
        video: $('video'), canvas: $('stage'), cameraBtn: $('camera-btn'), cameraStatus: $('camera-status'),
        handsCount: $('hands-count'), frameStatus: $('frame-status'), pinchStatus: $('pinch-status'),
        activeFilter: $('active-filter'), activeCss: $('active-css'),
        snapshotTitle: $('snapshot-title'), snapshotBtn: $('snapshot-btn'), snapshotStatus: $('snapshot-status')
    };
    const ctx = els.canvas.getContext('2d');
    const W = els.canvas.width, H = els.canvas.height;

    const state = {
        hands: [],              // поточні руки: масиви з 21 точки {x,y,z}
        frameActive: false,     // сервер підтвердив рамку
        activeFilter: null,     // {id, name, css}
        pinchKey: null, pinchCount: 0,
        camera: { on: false, landmarker: null, stream: null, lastVideoTime: -1, lastSent: 0, busy: false }
    };

    // ---------- демо-сцена (замість відео, коли камера вимкнена) ----------
    const scene = document.createElement('canvas');
    scene.width = W; scene.height = H;
    (() => {
        const s = scene.getContext('2d');
        const g = s.createLinearGradient(0, 0, W, H);
        g.addColorStop(0, '#ff6b6b'); g.addColorStop(0.5, '#845ef7'); g.addColorStop(1, '#20c997');
        s.fillStyle = g; s.fillRect(0, 0, W, H);
        [['#ffd43b', 140, 120, 70], ['#4dabf7', 500, 360, 90], ['#ff4d4f', 320, 240, 95], ['#51cf66', 520, 110, 50]]
            .forEach(([c, x, y, r]) => { s.fillStyle = c; s.beginPath(); s.arc(x, y, r, 0, Math.PI * 2); s.fill(); });
        s.fillStyle = 'rgba(255,255,255,.85)'; s.font = 'bold 28px sans-serif';
        s.save(); s.scale(-1, 1); s.fillText('DEMO', -W + 20, 40); s.restore(); // дзеркально, бо canvas віддзеркалено CSS
    })();

    // ---------- рендер кожного кадру ----------
    function frameRect(hands) {
        if (hands.length !== 2) return null;
        const pts = hands.flatMap(h => [h[THUMB_TIP], h[INDEX_TIP]]);
        const xs = pts.map(p => Math.min(1, Math.max(0, p.x))), ys = pts.map(p => Math.min(1, Math.max(0, p.y)));
        const x = Math.min(...xs), y = Math.min(...ys);
        return { x: x * W, y: y * H, w: (Math.max(...xs) - x) * W, h: (Math.max(...ys) - y) * H };
    }

    function render() {
        const source = state.camera.on ? els.video : scene;
        ctx.filter = 'none';
        ctx.drawImage(source, 0, 0, W, H);

        const rect = state.frameActive ? frameRect(state.hands) : null;
        if (rect) {
            if (state.activeFilter) {
                ctx.save();
                ctx.beginPath(); ctx.rect(rect.x, rect.y, rect.w, rect.h); ctx.clip();
                ctx.filter = state.activeFilter.css;
                ctx.drawImage(source, 0, 0, W, H);
                ctx.restore();
            }
            ctx.save();
            ctx.setLineDash([10, 6]); ctx.lineWidth = 3; ctx.strokeStyle = '#ffffff';
            ctx.strokeRect(rect.x, rect.y, rect.w, rect.h);
            ctx.restore();
        }

        for (const hand of state.hands) drawHand(hand);
        requestAnimationFrame(render);
    }

    function drawHand(lm) {
        ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(77,171,247,.9)';
        for (const [a, b] of CONNECTIONS) {
            ctx.beginPath(); ctx.moveTo(lm[a].x * W, lm[a].y * H); ctx.lineTo(lm[b].x * W, lm[b].y * H); ctx.stroke();
        }
        ctx.fillStyle = '#ffd43b';
        for (const p of lm) { ctx.beginPath(); ctx.arc(p.x * W, p.y * H, 4, 0, Math.PI * 2); ctx.fill(); }
    }

    // ---------- аналіз на сервері ----------
    async function analyze(hands) {
        const response = await fetch('/api/studio/analyze', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ hands: hands.map(h => ({ landmarks: h.map(p => ({ x: p.x, y: p.y, z: p.z ?? 0 })) })) })
        });
        if (!response.ok) throw new Error((await response.json()).error ?? 'Помилка аналізу');
        return response.json();
    }

    async function processHands(hands) {
        const result = await analyze(hands);

        els.handsCount.textContent = result.hands.length;
        state.frameActive = result.frameActive;
        els.frameStatus.textContent = result.frameActive ? 'активна' : 'немає';
        els.frameStatus.className = 'badge status-pill ' + (result.frameActive ? 'text-bg-success' : 'text-bg-secondary');

        if (result.pinch) {
            els.pinchStatus.textContent = FINGER_NAMES[result.pinch] + (result.pinchFilter ? '' : ' (не прив\'язано)');
        } else {
            els.pinchStatus.textContent = '—';
        }

        // Щипок вмикає фільтр, лише якщо стабільно тримається кілька кадрів.
        const key = result.pinch ?? 'none';
        if (key === state.pinchKey) state.pinchCount++;
        else { state.pinchKey = key; state.pinchCount = 1; }
        if (state.pinchCount === STABLE_FRAMES && result.pinchFilter) setActiveFilter(result.pinchFilter);

        return result;
    }

    function setActiveFilter(filter) {
        state.activeFilter = filter;
        els.activeFilter.textContent = filter ? filter.name : 'не обрано';
        els.activeCss.textContent = filter ? filter.css : '';
        document.querySelectorAll('.filter-chip').forEach(c => c.classList.toggle('active', filter && Number(c.dataset.id) === filter.id));
    }

    // ---------- демо-режим: синтетичні руки ----------
    /**
     * Рука за шаблоном пальців (TIMRP) або щипком (pinch = 1..4).
     * Геометрія в умовних одиницях, далі поворот/масштаб/зсув у нормалізовані координати.
     */
    function syntheticHand({ pattern = '11111', pinch = 0, x = 0.5, y = 0.85, scale = 0.15, rotation = 0 }) {
        const ext = [...pattern].map(c => c === '1');
        const raw = [[0, 0], [-0.3, -0.2], [-0.55, -0.45], [-0.75, -0.65], ext[0] ? [-1.1, -1.0] : [-0.1, -0.9]];
        [-0.3, 0, 0.25, 0.5].forEach((fx, i) => {
            if (pinch === i + 1) raw.push([fx, -1], [fx, -1.4], [fx - 0.15, -1.45], [fx - 0.3, -1.35]);
            else if (pinch || ext[i + 1]) raw.push([fx, -1], [fx, -1.4], [fx, -1.65], [fx, -1.9]);
            else raw.push([fx, -1], [fx, -1.4], [fx, -1.25], [fx, -1.05]);
        });
        if (pinch) { const tip = raw[5 + (pinch - 1) * 4 + 3]; raw[4] = [tip[0] + 0.03, tip[1] + 0.02]; }

        const a = rotation * Math.PI / 180, cos = Math.cos(a), sin = Math.sin(a);
        return raw.map(([px, py]) => ({ x: x + (px * cos - py * sin) * scale, y: y + (px * sin + py * cos) * scale, z: 0 }));
    }

    const DEMOS = {
        frame: () => [
            syntheticHand({ pattern: '11000', x: 0.32, y: 0.85 }),
            syntheticHand({ pattern: '11000', x: 0.68, y: 0.15, rotation: 180 })
        ],
        'one-l': () => [syntheticHand({ pattern: '11000', x: 0.4, y: 0.85 })],
        pinch: (finger) => [syntheticHand({ pinch: finger, x: 0.6, y: 0.85 })],
        clear: () => []
    };

    async function simulate(kind, finger) {
        state.hands = DEMOS[kind](finger);
        let result;
        for (let i = 0; i < STABLE_FRAMES; i++) result = await processHands(state.hands);
        return result;
    }

    // ---------- камера + MediaPipe (2 руки) ----------
    async function startCamera() {
        els.cameraBtn.disabled = true;
        els.cameraStatus.textContent = 'Завантаження моделі…';
        try {
            if (!state.camera.landmarker) {
                const vision = await import(MEDIAPIPE_URL);
                const fileset = await vision.FilesetResolver.forVisionTasks(`${MEDIAPIPE_URL}/wasm`);
                state.camera.landmarker = await vision.HandLandmarker.createFromOptions(fileset, {
                    baseOptions: { modelAssetPath: MODEL_URL, delegate: 'GPU' },
                    runningMode: 'VIDEO',
                    numHands: 2
                });
            }
            els.cameraStatus.textContent = 'Запит доступу до камери…';
            state.camera.stream = await navigator.mediaDevices.getUserMedia({ video: { width: 640, height: 480 } });
            els.video.srcObject = state.camera.stream;
            await els.video.play();
            state.camera.on = true;
            els.cameraBtn.textContent = 'Вимкнути камеру';
            els.cameraStatus.textContent = 'Камера працює';
            requestAnimationFrame(cameraLoop);
        } catch (e) {
            els.cameraStatus.textContent = 'Не вдалося увімкнути камеру: ' + e.message;
        } finally {
            els.cameraBtn.disabled = false;
        }
    }

    function stopCamera() {
        state.camera.on = false;
        state.camera.stream?.getTracks().forEach(t => t.stop());
        els.video.srcObject = null;
        state.hands = [];
        state.frameActive = false;
        els.cameraBtn.textContent = 'Увімкнути камеру';
        els.cameraStatus.textContent = 'Без камери показується демо-сцена.';
    }

    function cameraLoop() {
        const cam = state.camera;
        if (!cam.on) return;
        if (els.video.currentTime !== cam.lastVideoTime) {
            cam.lastVideoTime = els.video.currentTime;
            const now = performance.now();
            state.hands = cam.landmarker.detectForVideo(els.video, now).landmarks ?? [];
            if (!cam.busy && now - cam.lastSent > SEND_INTERVAL_MS) {
                cam.busy = true;
                cam.lastSent = now;
                processHands(state.hands).catch(console.error).finally(() => { cam.busy = false; });
            }
        }
        requestAnimationFrame(cameraLoop);
    }

    // ---------- знімок ----------
    async function saveSnapshot() {
        els.snapshotBtn.disabled = true;
        try {
            // canvas віддзеркалено через CSS — зберігаємо так, як бачить користувач
            const out = document.createElement('canvas');
            out.width = W; out.height = H;
            const o = out.getContext('2d');
            o.translate(W, 0); o.scale(-1, 1); o.drawImage(els.canvas, 0, 0);

            const title = els.snapshotTitle.value.trim() || `Знімок ${new Date().toLocaleString('uk-UA')}`;
            const response = await fetch('/api/studio/snapshots', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    title,
                    imageDataUrl: out.toDataURL('image/jpeg', 0.9),
                    filterPresetId: state.frameActive && state.activeFilter ? state.activeFilter.id : null
                })
            });
            const data = await response.json();
            if (!response.ok) throw new Error(data.error ?? 'Не вдалося зберегти');
            els.snapshotStatus.className = 'small mt-2 text-success';
            els.snapshotStatus.innerHTML = `Збережено! <a id="saved-snapshot-link" href="${data.url}">Відкрити знімок</a>`;
        } catch (e) {
            els.snapshotStatus.className = 'small mt-2 text-danger';
            els.snapshotStatus.textContent = e.message;
        } finally {
            els.snapshotBtn.disabled = false;
        }
    }

    // ---------- події ----------
    els.cameraBtn.addEventListener('click', () => (state.camera.on ? stopCamera() : startCamera()));
    els.snapshotBtn.addEventListener('click', saveSnapshot);
    document.querySelectorAll('.filter-chip').forEach(chip => chip.addEventListener('click', () =>
        setActiveFilter({ id: Number(chip.dataset.id), name: chip.dataset.name, css: chip.dataset.css })));
    document.querySelectorAll('.demo-btn').forEach(btn => btn.addEventListener('click', async () => {
        btn.disabled = true;
        try { await simulate(btn.dataset.demo, Number(btn.dataset.finger || 0)); }
        catch (e) { console.error(e); }
        finally { btn.disabled = false; }
    }));

    requestAnimationFrame(render);
    window.studio = { simulate, syntheticHand, processHands, state };
})();
