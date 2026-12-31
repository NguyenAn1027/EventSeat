(() => {
    const get = id => document.getElementById(id);
    const form = get('gate-form');
    const video = get('gate-video');
    const scanner = get('scanner');
    const start = get('scan-start');
    const stop = get('scan-stop');
    const status = get('scan-status');
    const canvas = document.createElement('canvas');
    const ctx = canvas.getContext('2d', {willReadFrequently: true});
    let stream, timer, generation = 0, busy = false, audio;
    const supported = window.isSecureContext && navigator.mediaDevices?.getUserMedia && window.jsQR && ctx;
    scanner.hidden = false;
    function soundOn() {
        try {
            audio ??= new AudioContext();
            audio.resume().catch(() => {});
        } catch { /* Visual result remains available. */ }
    }
    function beep(ok) {
        if (!audio || audio.state !== 'running') return;
        const tone = audio.createOscillator(), gain = audio.createGain();
        tone.connect(gain).connect(audio.destination);
        tone.frequency.value = ok ? 880 : 220;
        gain.gain.value = 0.12;
        gain.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + 0.35);
        tone.start();
        tone.stop(audio.currentTime + 0.36);
    }
    function closeCamera() {
        generation++;
        clearTimeout(timer);
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        video.srcObject = null;
        canvas.width = 0;
        scanner.classList.remove('scanning');
        start.hidden = false;
        stop.hidden = true;
        start.disabled = busy || !supported;
    }
    function resetResult() {
        scanner.removeAttribute('data-result');
        const result = get('gate-readout');
        result.removeAttribute('data-status');
        result.firstElementChild.hidden = true;
    }
    async function check(code) {
        if (busy) return;
        busy = true;
        closeCamera();
        resetResult();
        const submit = form.querySelector('button');
        submit.disabled = true;
        status.textContent = 'Đang xác thực vé…';
        get('gate-show').disabled = true;
        get('gate-selection').querySelector('button').disabled = true;
        const data = new FormData(form);
        data.set('code', code);
        get('qr-code').value = '';
        try {
            const response = await fetch(form.action, {method:'POST', body:data, signal:AbortSignal.timeout(15000)});
            if (!response.ok || response.redirected) throw Error();
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            const result = doc.getElementById('gate-readout');
            const state = result?.dataset.status;
            if (!state) throw Error();
            get('gate-readout').replaceWith(result);
            get('gate-total').replaceWith(doc.getElementById('gate-total'));
            scanner.dataset.result = state;
            status.textContent = result.querySelector('h2').textContent.trim();
            beep(state === 'ok');
        } catch {
            status.textContent = 'Chưa xác nhận được kết quả. Kiểm tra lịch sử và kết nối trước khi thử lại.';
        } finally {
            busy = false;
            start.textContent = 'Quét vé tiếp theo';
            start.disabled = !supported;
            get('gate-show').disabled = false;
            get('gate-selection').querySelector('button').disabled = false;
            submit.disabled = false;
        }
    }
    function scan() {
        if (!stream) return;
        if (video.readyState >= 2 && video.videoWidth) {
            // Decode only the visible guide, even when object-fit crops a landscape stream.
            const scale = Math.max(video.clientWidth / video.videoWidth, video.clientHeight / video.videoHeight);
            const size = Math.min(video.videoWidth, video.videoHeight,
                Math.round(scanner.querySelector('.scan-guide').clientHeight / scale));
            const width = Math.min(800, size);
            canvas.width = canvas.height = width;
            ctx.drawImage(video, (video.videoWidth-size)/2, (video.videoHeight-size)/2, size, size, 0, 0, width, width);
            const qr = jsQR(ctx.getImageData(0,0,width,width).data, width, width, {inversionAttempts:'dontInvert'});
            if (qr?.data.startsWith('eventseat:ticket:') && qr.data.length <= 512) {
                check(qr.data);
                return;
            }
            if (qr) status.textContent = 'Không phải mã vé EventSeat. Vui lòng đưa đúng QR vào khung.';
        }
        timer = setTimeout(readFrame, 150);
    }
    function readFrame() {
        try { scan(); }
        catch {
            closeCamera();
            status.textContent = 'Không đọc được hình ảnh. Thử mở lại camera hoặc nhập mã thủ công.';
        }
    }
    get('gate-show').addEventListener('change', () => {
        closeCamera();
        get('gate-controls').disabled = true;
        get('gate-readout').hidden = true;
        get('gate-total').hidden = true;
        get('gate-selection').requestSubmit();
    });
    start.onclick = async () => {
        soundOn();
        resetResult();
        const token = ++generation;
        start.hidden = true;
        stop.hidden = false;
        status.textContent = 'Đang chờ quyền camera…';
        try {
            const media = await navigator.mediaDevices.getUserMedia({
                video: {facingMode:{ideal:'environment'}, width:{ideal:1280}}, audio:false
            });
            if (generation !== token) {
                media.getTracks().forEach(t => t.stop());
                return;
            }
            stream = media;
            stream.getVideoTracks()[0].onended = () => {
                if (generation === token) stop.click();
            };
            video.srcObject = stream;
            await video.play();
            if (generation !== token) return;
            scanner.classList.add('scanning');
            status.textContent = 'Đưa một mã QR vào giữa khung để check-in.';
            readFrame();
        } catch (err) {
            if (generation !== token) return;
            closeCamera();
            status.textContent = err.name === 'NotAllowedError'
                ? 'Chưa được cấp quyền camera. Cho phép truy cập hoặc nhập mã thủ công.'
                : 'Không mở được camera. Kiểm tra thiết bị hoặc nhập mã thủ công.';
        }
    };
    stop.onclick = () => {
        closeCamera();
        status.textContent = 'Đã tắt camera.';
    };
    window.addEventListener('pagehide', closeCamera);
    document.addEventListener('visibilitychange', () => {
        if (document.hidden && !stop.hidden) stop.click();
    });
    if (!supported) {
        start.disabled = true;
        status.textContent = 'Camera cần HTTPS hoặc localhost và trình duyệt hỗ trợ. Hãy nhập mã bên dưới.';
    }
    form.addEventListener('submit', e => {
        e.preventDefault();
        soundOn();
        check(get('qr-code').value);
    });
})();
