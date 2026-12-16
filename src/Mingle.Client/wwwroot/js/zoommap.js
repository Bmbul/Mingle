// A map you zoom: two fingers, or Ctrl + wheel (a trackpad pinch); one finger scrolls as usual.
// The holder keeps its size and the svg inside grows past it. Zoom 1 is the whole map. A map keeps its zoom and
// place when the page draws it anew for the next stage of the same game (the same key).
(function () {
    const most = 4;
    let kept = null;

    function attach(el, key, fill) {
        const svg = el.querySelector('svg');
        const box = svg.viewBox.baseVal;
        let pinch = null;

        const fit = () => Math.min(el.offsetWidth / box.width, el.offsetHeight / box.height);
        // Empty space beside the map, when it doesn't fill the holder one way.
        const gap = (s) => [Math.max(0, el.offsetWidth - box.width * s) / 2, Math.max(0, el.offsetHeight - box.height * s) / 2];

        // The map's point under a point of the holder.
        function at(px, py) {
            const s = fit() * kept.z, [gx, gy] = gap(s);
            return [(el.scrollLeft + px - gx) / s, (el.scrollTop + py - gy) / s];
        }

        // Zoom, with the map's point (mx, my) under the holder's point (px, py).
        function show(z, mx, my, px = el.offsetWidth / 2, py = el.offsetHeight / 2) {
            if (!el.offsetWidth) return;
            z = Math.min(most, Math.max(1, z));
            const s = fit() * z, [gx, gy] = gap(s);
            svg.style.width = Math.max(el.offsetWidth, box.width * s) + 'px';
            svg.style.height = Math.max(el.offsetHeight, box.height * s) + 'px';
            kept.z = z;
            el.scrollLeft = mx * s + gx - px;
            el.scrollTop = my * s + gy - py;
            keep();
        }

        function keep() { [kept.x, kept.y] = at(el.offsetWidth / 2, el.offsetHeight / 2); }

        const spread = (t) => Math.hypot(t[0].clientX - t[1].clientX, t[0].clientY - t[1].clientY) || 1;
        function middle(t) {
            const r = el.getBoundingClientRect();
            return [(t[0].clientX + t[1].clientX) / 2 - r.left, (t[0].clientY + t[1].clientY) / 2 - r.top];
        }

        function start(e) {
            pinch = e.touches.length === 2 ? { from: spread(e.touches), z: kept.z, point: at(...middle(e.touches)) } : null;
        }
        function move(e) {
            if (!pinch || e.touches.length !== 2) return;
            if (e.cancelable) e.preventDefault();
            show(pinch.z * spread(e.touches) / pinch.from, ...pinch.point, ...middle(e.touches));
        }
        function end() { pinch = null; }
        function wheel(e) {
            if (!e.ctrlKey) return;
            e.preventDefault();
            const r = el.getBoundingClientRect(), p = [e.clientX - r.left, e.clientY - r.top];
            show(kept.z * Math.exp(-e.deltaY / 200), ...at(...p), ...p);
        }

        if (kept?.key !== key) {
            // A wide map starts as tall as its holder, so its castles are big enough to tap.
            kept = { key, z: fill ? el.offsetHeight / box.height / fit() : 1, x: box.width / 2, y: box.height / 2 };
        }
        el.addEventListener('touchstart', start, { passive: true });
        el.addEventListener('touchmove', move, { passive: false });
        el.addEventListener('touchend', end);
        el.addEventListener('touchcancel', end);
        el.addEventListener('wheel', wheel, { passive: false });
        el.addEventListener('scroll', keep, { passive: true });
        const size = new ResizeObserver(() => show(kept.z, kept.x, kept.y)); // also draws it the first time
        size.observe(el);

        return { detach: () => size.disconnect() };
    }

    window.mingleMap = { attach };
})();
