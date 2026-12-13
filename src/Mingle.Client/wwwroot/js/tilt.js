// «On your forehead»: the phone is held to the forehead, screen to the others. Tipping the screen to the floor means
// guessed, to the ceiling skipped; the phone has to come back upright before it counts again.
// Where the page stands is the direction of "up" in the phone's own axes, so it works the same whichever side the
// phone is turned to, on Android and iPhone. While the sensor works <html> has .tilts (the buttons hide), and .flip
// when the phone is turned the other way, so that the word is never upside down.
(function () {
    const root = document.documentElement;
    let allowed, listener;

    // iPhone gives the sensor, and the sound, only when asked from inside a tap.
    document.addEventListener('click', function (e) {
        if (!e.target.closest('[data-tilt]')) return;
        mingle.sound();
        const ask = window.DeviceOrientationEvent && DeviceOrientationEvent.requestPermission;
        allowed = ask ? ask.call(DeviceOrientationEvent).catch(function () { }) : null;
    }, true);

    function stop() {
        if (listener) window.removeEventListener('deviceorientation', listener);
        listener = null;
        root.classList.remove('tilts', 'flip');
    }

    window.mingleTilt = {
        stop: stop,
        start: async function (ref) {
            stop();
            let ready = false;
            listener = onTurn;
            await allowed;
            if (listener !== onTurn) return; // stopped meanwhile
            function onTurn(e) {
                if (e.beta === null || e.gamma === null) return; // a computer
                root.classList.add('tilts');
                const b = e.beta * Math.PI / 180, g = e.gamma * Math.PI / 180;
                const face = Math.cos(b) * Math.cos(g), side = -Math.cos(b) * Math.sin(g);
                if (Math.abs(side) > 0.5) root.classList.toggle('flip', side < 0);
                if (Math.abs(face) < 0.35) ready = true;
                else if (ready && Math.abs(face) > 0.6) {
                    ready = false;
                    ref.invokeMethodAsync('Tilted', face < 0);
                }
            }
            window.addEventListener('deviceorientation', onTurn);
        }
    };
})();
