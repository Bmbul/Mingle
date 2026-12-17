// A map you zoom: two fingers, or Ctrl + wheel (a trackpad pinch); one finger drags it.
// Both are done here, not by the browser: a scroll the browser has begun can't be stopped when a second finger lands,
// and the two would fight over the map (touch-action: none in the CSS).
// The holder keeps its size and the svg inside grows past it. Zoom 1 is the whole map. A map keeps its zoom and
// place when the page draws it anew for the next stage of the same game (the same key).
(function () {
    const most = 4;
    let kept = null;

    function attach(el, key, fill, start) {
        const svg = el.querySelector('svg');
        const box = svg.viewBox.baseVal;
        let pinch = null, drag = null, glide = 0, dragged = false;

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

        // Moves the map; what it can't move up or down scrolls the page. Gives back the part too small to show.
        function pan(dx, dy) {
            const x = el.scrollLeft, y = el.scrollTop;
            el.scrollLeft += dx;
            el.scrollTop += dy;
            const left = dy - (el.scrollTop - y), page = Math.abs(left) >= 1;
            if (page) window.scrollBy({ top: left, behavior: 'instant' });
            const side = dx - (el.scrollLeft - x);
            return [Math.abs(side) < 1 ? side : 0, page ? 0 : left];
        }

        // Every finger that lands or lifts starts the move afresh from where the fingers are now.
        function fingers(e) {
            cancelAnimationFrame(glide);
            const t = [...e.touches].filter((f) => el.contains(f.target));
            if (e.type === 'touchstart' && t.length === 1) dragged = false;
            const flung = !t.length && drag?.on && e.timeStamp - drag.time < 60 ? drag : null;
            pinch = t.length === 2 ? { from: spread(t), z: kept.z, point: at(...middle(t)) } : null;
            drag = t.length === 1 ? { x: t[0].clientX, y: t[0].clientY, time: e.timeStamp, vx: 0, vy: 0, on: dragged } : null;
            if (pinch) dragged = true;
            if (flung) slide(flung.vx, flung.vy);
        }

        function move(e) {
            const t = [...e.touches].filter((f) => el.contains(f.target));
            if (pinch && t.length === 2) {
                if (e.cancelable) e.preventDefault();
                show(pinch.z * spread(t) / pinch.from, ...pinch.point, ...middle(t));
            } else if (drag && t.length === 1) {
                const { clientX: x, clientY: y } = t[0];
                if (!drag.on && Math.hypot(x - drag.x, y - drag.y) < 8) return; // still a tap
                if (e.cancelable) e.preventDefault();
                if (!drag.on) { drag.on = dragged = true; drag.x = x; drag.y = y; } // no jump by those 8
                const dx = drag.x - x, dy = drag.y - y, ms = Math.max(8, e.timeStamp - drag.time);
                const [restX, restY] = pan(dx, dy);
                drag.vx = drag.vx * .6 + dx / ms * .4;
                drag.vy = drag.vy * .6 + dy / ms * .4;
                drag.x = x + restX; drag.y = y + restY; drag.time = e.timeStamp;
            }
        }

        // Let go while moving: the map slides on a little.
        function slide(vx, vy) {
            let last = performance.now(), restX = 0, restY = 0;
            const step = (now) => {
                const ms = Math.min(40, Math.max(0, now - last)); last = now;
                [restX, restY] = pan(vx * ms + restX, vy * ms + restY);
                const slow = Math.exp(-ms / 250);
                vx *= slow; vy *= slow;
                if (Math.hypot(vx, vy) > .03) glide = requestAnimationFrame(step);
            };
            glide = requestAnimationFrame(step);
        }

        // Lifting a finger after a drag or a zoom is not a tap on the castle under it.
        function click(e) {
            if (!dragged) return;
            dragged = false;
            e.stopPropagation();
            e.preventDefault();
        }

        function wheel(e) {
            if (!e.ctrlKey) return;
            e.preventDefault();
            const r = el.getBoundingClientRect(), p = [e.clientX - r.left, e.clientY - r.top];
            show(kept.z * Math.exp(-e.deltaY / 200), ...at(...p), ...p);
        }

        if (kept?.key !== key) {
            // A wide map starts as tall as its holder, so its castles are big enough to tap.
            kept = { key, z: start ?? (fill ? el.offsetHeight / box.height / fit() : 1), x: box.width / 2, y: box.height / 2 };
        }
        el.addEventListener('touchstart', fingers, { passive: true });
        el.addEventListener('touchmove', move, { passive: false });
        el.addEventListener('touchend', fingers);
        el.addEventListener('touchcancel', fingers);
        el.addEventListener('click', click, true);
        el.addEventListener('wheel', wheel, { passive: false });
        el.addEventListener('scroll', keep, { passive: true });
        const size = new ResizeObserver(() => show(kept.z, kept.x, kept.y)); // also draws it the first time
        size.observe(el);

        // Slides to a point that is out of sight, unless a finger is on the map.
        function look(x, y) {
            if (pinch || drag || !el.offsetWidth) return;
            show(kept.z, kept.x, kept.y); // on a new page it may not be drawn yet
            const s = fit() * kept.z, [gx, gy] = gap(s), near = 24;
            const px = x * s + gx - el.scrollLeft, py = y * s + gy - el.scrollTop;
            if (px > near && py > near && px < el.offsetWidth - near && py < el.offsetHeight - near) return;
            el.scrollTo({ left: x * s + gx - el.offsetWidth / 2, top: y * s + gy - el.offsetHeight / 2, behavior: 'smooth' });
        }

        return { look, detach: () => { size.disconnect(); cancelAnimationFrame(glide); } };
    }

    window.mingleMap = { attach };
})();
