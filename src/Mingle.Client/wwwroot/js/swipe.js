// Swipe left on any ".swipe-row" (touch or mouse): its ".swipe-content" slides open to uncover the
// row's ".swipe-actions" buttons (Edit, Delete) and stays open until you tap elsewhere.
// Vertical drags scroll the page as usual, and the click that ends a drag never opens the row.
// Touch uses touch events: once a finger clearly moves sideways, the page is told not to scroll, which is the
// only reliable way on iPhone (WebKit cancels pointer-based swipes as soon as it starts scrolling).
// A mouse uses pointer events.
(function () {
    let row = null, content = null, startX = 0, startY = 0, startOffset = 0, dx = 0, dragging = false;
    let pointerId = null;   // the mouse pointer being tracked, if any
    let openRow = null;
    let suppressUntil = 0, suppressIn = null;

    const actionsWidth = r => r.querySelector('.swipe-actions')?.offsetWidth ?? 0;

    function slide(r, x, animate, then) {
        const c = r.querySelector('.swipe-content');
        if (!c) return;
        c.style.transition = animate ? 'transform 0.15s ease-out' : '';
        c.style.transform = x ? `translateX(${x}px)` : '';
        if (animate) setTimeout(() => { c.style.transition = ''; if (then) then(); }, 150);
        else if (then) then();
    }

    function close(r, animate = true) {
        if (!r) return;
        if (openRow === r) openRow = null;
        slide(r, 0, animate, () => r.classList.remove('open', 'swiping'));
    }

    function reset() { row = null; content = null; pointerId = null; dx = 0; dragging = false; }

    // A finger or the mouse goes down. Returns false when the gesture is not ours.
    function start(target, x, y) {
        // A tap anywhere but on an open row's buttons closes it (and the tap does nothing else).
        if (openRow && !target.closest('.swipe-actions')) {
            const wasOpen = openRow;
            close(openRow);
            if (wasOpen.contains(target)) { suppressUntil = Date.now() + 600; suppressIn = wasOpen; reset(); return false; }
        }
        const r = target.closest('.swipe-row');
        if (!r || target.closest('.swipe-actions')) return false;
        row = r; content = r.querySelector('.swipe-content');
        startX = x; startY = y; dx = 0; dragging = false;
        startOffset = r.classList.contains('open') ? -actionsWidth(r) : 0;
        return true;
    }

    // The finger or mouse moves. Returns true while the row is being dragged sideways.
    function move(x, y) {
        if (!row || !content) return false;
        const mx = x - startX, my = y - startY;
        if (!dragging) {
            if (Math.abs(my) > 12 && Math.abs(my) > Math.abs(mx) * 1.2) { reset(); return false; } // a scroll, not a swipe
            if (mx > -8 || Math.abs(mx) < Math.abs(my) * 1.2) return false; // mostly sideways, a little slant is fine
            dragging = true;
            row.classList.add('swiping');
        }
        // The card stops where the buttons end, so the gap between them stays the same.
        dx = Math.max(-actionsWidth(row), Math.min(0, startOffset + mx));
        content.style.transform = `translateX(${dx}px)`;
        return true;
    }

    function end() {
        if (!row) return;
        const r = row, moved = dx, wasDragging = dragging;
        reset();
        if (!wasDragging) return;
        suppressUntil = Date.now() + 400; suppressIn = r;

        if (-moved > Math.min(60, actionsWidth(r) / 2)) {
            if (openRow && openRow !== r) close(openRow);
            openRow = r;
            r.classList.add('open');
            slide(r, -actionsWidth(r), true);
        } else {
            close(r);
        }
    }

    // Touch (phones).
    document.addEventListener('touchstart', e => {
        if (e.touches.length !== 1) { if (row) end(); return; }
        start(e.target, e.touches[0].clientX, e.touches[0].clientY);
    }, { passive: true });
    document.addEventListener('touchmove', e => {
        if (!row || e.touches.length !== 1) return;
        // Once the drag is sideways, keep the browser from scrolling or taking the gesture over.
        if (move(e.touches[0].clientX, e.touches[0].clientY) && e.cancelable) e.preventDefault();
    }, { passive: false });
    document.addEventListener('touchend', end);
    document.addEventListener('touchcancel', end);

    // Mouse (and pen). Touch is left to the handlers above.
    document.addEventListener('pointerdown', e => {
        if (e.pointerType === 'touch' || e.button > 0) return;
        if (start(e.target, e.clientX, e.clientY)) pointerId = e.pointerId;
    });
    document.addEventListener('pointermove', e => {
        if (e.pointerType === 'touch' || e.pointerId !== pointerId) return;
        const wasDragging = dragging;
        if (move(e.clientX, e.clientY) && !wasDragging) {
            try { row.setPointerCapture(pointerId); } catch { }
        }
    });
    const pointerEnd = e => { if (e.pointerType !== 'touch' && e.pointerId === pointerId) end(); };
    document.addEventListener('pointerup', pointerEnd);
    document.addEventListener('pointercancel', pointerEnd);
    // The browser can drop the pointer without a pointerup (released outside the window): end the swipe there too.
    document.addEventListener('lostpointercapture', pointerEnd);
    window.addEventListener('blur', () => {
        if (row && dragging) { const r = row; reset(); close(r); }
    });

    // Dragging a link or text with a mouse would start the browser's own drag and cancel the swipe.
    document.addEventListener('dragstart', e => {
        if (e.target.closest?.('.swipe-row')) e.preventDefault();
    });

    // The click that ends a drag, or closes an open row, must not also open the row.
    window.addEventListener('click', e => {
        if (Date.now() < suppressUntil && suppressIn?.contains(e.target)
            && !e.target.closest('.swipe-actions')) {
            e.stopPropagation();
            e.preventDefault();
        }
    }, true);

    // Blazor re-renders rows; an action button leaves the page, so forget a row that is gone.
    window.addEventListener('click', e => {
        if (e.target.closest('.swipe-actions')) setTimeout(() => { if (openRow && !openRow.isConnected) openRow = null; }, 0);
    });
})();

// Pages with dots (".pager"): the dots follow the scroll position, and tapping a dot scrolls there.
(function () {
    document.addEventListener('scroll', e => {
        const pages = e.target;
        if (!(pages instanceof Element) || !pages.classList.contains('pager-pages')) return;
        const index = Math.round(pages.scrollLeft / Math.max(1, pages.clientWidth));
        const pager = pages.closest('.pager');
        pager.querySelectorAll('.pager-dot').forEach((dot, i) => dot.classList.toggle('on', i === index));
        pager.querySelectorAll('.pager-tab').forEach((tab, i) => {
            tab.classList.toggle('on', i === index);
            tab.setAttribute('aria-selected', i === index ? 'true' : 'false');
            if (i === index) tab.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        });
    }, true);

    document.addEventListener('click', e => {
        const dot = e.target.closest?.('.pager-dot, .pager-tab');
        if (!dot) return;
        const pages = dot.closest('.pager')?.querySelector('.pager-pages');
        pages?.scrollTo({ left: Number(dot.dataset.page) * pages.clientWidth, behavior: 'smooth' });
    });

    // A mouse drags the pages and every row that slides sideways (tabs, friends, decks), as a finger does
    // (touch scrolls them on its own).
    const rows = '.pager-pages, .pager-tabs, .shop-kinds, .recent-row, .you-faces, .invite-scroll, .chips-row';
    let el = null, startX = 0, startY = 0, startLeft = 0, pointerId = null, dragging = false, suppressUntil = 0;

    document.addEventListener('pointerdown', e => {
        if (e.pointerType === 'touch' || e.button !== 0 || e.target.closest('input, textarea, select, .swipe-row')) return;
        el = e.target.closest(rows);
        if (!el) return;
        startX = e.clientX; startY = e.clientY; startLeft = el.scrollLeft; pointerId = e.pointerId; dragging = false;
    });
    document.addEventListener('pointermove', e => {
        if (!el || e.pointerId !== pointerId) return;
        const dx = e.clientX - startX;
        if (!dragging) {
            if (Math.abs(dx) < 8 || Math.abs(dx) < Math.abs(e.clientY - startY)) return;
            dragging = true;
            el.classList.add('mouse-drag');
            try { el.setPointerCapture(pointerId); } catch { }
        }
        el.scrollLeft = startLeft - dx;
    });
    const drop = e => {
        if (!el || e.pointerId !== pointerId) return;
        const row = el, moved = row.scrollLeft - startLeft, width = row.clientWidth;
        el = null;
        if (!dragging) return;
        suppressUntil = Date.now() + 100;
        if (!row.classList.contains('pager-pages')) {
            row.style.scrollSnapType = 'none'; // it stays where it was dropped; snapping back on would make it jump
            row.classList.remove('mouse-drag');
            return;
        }
        // A short drag is enough to turn the page. Snapping comes back after the slide, or it would cut it short.
        const page = Math.round(startLeft / width) + (Math.abs(moved) > Math.min(60, width / 4) ? Math.sign(moved) : 0);
        row.scrollTo({ left: page * width, behavior: 'smooth' });
        setTimeout(() => { if (el !== row) row.classList.remove('mouse-drag'); }, 1000);
    };
    document.addEventListener('pointerup', drop);
    document.addEventListener('pointercancel', drop);
    document.addEventListener('lostpointercapture', drop);

    // The browser's own dragging of a picture or link would cancel ours.
    document.addEventListener('dragstart', e => { if (el) e.preventDefault(); });
    // The click that ends a drag must not also pick a tile or a tab.
    window.addEventListener('click', e => {
        if (Date.now() < suppressUntil) { e.stopPropagation(); e.preventDefault(); }
    }, true);
})();

// The games sorted by type: a type's button slides the list to its games, and the lit button follows the list.
(function () {
    let tapped = false; // the last types may be too short to reach the edge, so a tapped one stays lit until the next slide
    const edge = list => list.getBoundingClientRect().left + parseFloat(getComputedStyle(list).paddingLeft);

    const light = button => {
        if (button.classList.contains('on')) return;
        const row = button.parentElement;
        row.querySelector('.on')?.classList.remove('on');
        button.classList.add('on');
        const b = button.getBoundingClientRect(), r = row.getBoundingClientRect();
        row.scrollTo({ left: row.scrollLeft + b.left + b.width / 2 - r.left - r.width / 2, behavior: 'smooth' });
    };

    document.addEventListener('click', e => {
        const button = e.target.closest?.('.game-types [data-type]');
        const list = button && document.querySelector('.game-lines');
        const tile = list?.querySelector(`[data-type="${button.dataset.type}"]`);
        if (!tile) return;
        tapped = true;
        light(button);
        list.scrollTo({ left: list.scrollLeft + tile.getBoundingClientRect().left - edge(list), behavior: 'smooth' });
    });

    const slid = e => { if (e.target.closest?.('.game-lines')) tapped = false; };
    document.addEventListener('pointerdown', slid);
    document.addEventListener('wheel', slid, { passive: true });

    document.addEventListener('scroll', e => {
        const list = e.target;
        if (tapped || !(list instanceof Element) || !list.classList.contains('game-lines')) return;
        const starts = [...list.querySelectorAll('[data-type]')];
        if (!starts.length) return;
        const end = list.scrollLeft >= list.scrollWidth - list.clientWidth - 2;
        const line = edge(list) + starts[0].offsetWidth / 2;
        const now = end ? starts.at(-1) : starts.findLast(t => t.getBoundingClientRect().left <= line) ?? starts[0];
        const button = document.querySelector(`.game-types [data-type="${now.dataset.type}"]`);
        if (button) light(button);
    }, true);
})();
