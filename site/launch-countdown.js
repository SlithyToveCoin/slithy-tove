// Use one UTC instant. Recalculate from the clock so sleep and background tabs
// do not make the countdown drift. Reaching zero does not switch networks.
(function (root, factory) {
  const api = factory();
  if (typeof module === 'object' && module.exports) module.exports = api;
  if (root && root.document) api.mount(root.document, root);
})(typeof window === 'undefined' ? null : window, function () {
  'use strict';
  const LAUNCH_ISO = '2027-01-01T17:00:00Z';
  const LAUNCH_TIME = Date.parse(LAUNCH_ISO);
  const REACHED = 'Launch time reached. Watch for the live-network announcement.';

  function remaining(now) {
    if (!Number.isFinite(now)) return null;
    const total = Math.max(0, Math.ceil((LAUNCH_TIME - now) / 1000));
    return {
      reached: now >= LAUNCH_TIME,
      days: Math.floor(total / 86400),
      hours: Math.floor(total / 3600) % 24,
      minutes: Math.floor(total / 60) % 60,
      seconds: total % 60
    };
  }

  function localTime(formatter) {
    return formatter.format(new Date(LAUNCH_TIME));
  }

  function mount(doc, win) {
    const timers = Array.from(doc.querySelectorAll('[data-launch-countdown]'));
    if (!timers.length) return;
    let interval;
    const parts = ['days', 'hours', 'minutes', 'seconds'];
    const labels = ['days', 'hours', 'mins', 'secs'];
    function createFields(timer) {
      timer.replaceChildren();
      return parts.map((part, index) => {
        const cell = doc.createElement('span');
        cell.className = 'launch-countdown-cell';
        const value = doc.createElement('b');
        value.textContent = '00';
        const label = doc.createElement('span');
        label.textContent = labels[index];
        cell.append(value, label);
        timer.append(cell);
        return value;
      });
    }
    const views = timers.map(timer => {
      timer.setAttribute('aria-live', 'off');
      const fields = createFields(timer);
      timer.title = 'The launch process begins at 17:00 UTC. Final checks come before mining opens.';
      return { timer, fields, finished: false };
    });

    try {
      const formatter = new win.Intl.DateTimeFormat(undefined, {
        month: 'short', day: 'numeric', year: 'numeric', hour: 'numeric',
        minute: '2-digit', timeZoneName: 'short'
      });
      for (const element of doc.querySelectorAll('[data-launch-local-time]')) {
        element.textContent = 'Your time: ' + localTime(formatter);
        element.hidden = false;
      }
    } catch (_) {
      // The UTC date in the HTML remains readable if local formatting is absent.
    }

    function stop() {
      if (interval !== undefined) win.clearInterval(interval);
      interval = undefined;
    }

    function render() {
      const value = remaining(win.Date.now());
      if (!value) return;
      for (const view of views) {
        if (value.reached) {
          if (!view.finished) {
            view.timer.textContent = REACHED;
            view.timer.classList.add('launch-countdown-finished');
            view.timer.removeAttribute('role');
            view.timer.removeAttribute('aria-label');
            view.finished = true;
          }
        } else {
          if (view.finished) {
            view.fields = createFields(view.timer);
            view.timer.classList.remove('launch-countdown-finished');
            view.timer.setAttribute('role', 'timer');
            view.finished = false;
          }
          parts.forEach((part, index) => {
            const text = String(value[part]).padStart(2, '0');
            if (view.fields[index].textContent !== text) view.fields[index].textContent = text;
          });
          view.timer.setAttribute('aria-label', `Launch in ${value.days} days, ${value.hours} hours, ${value.minutes} minutes, ${value.seconds} seconds`);
        }
        view.timer.hidden = false;
      }
      if (value.reached) stop();
    }

    function resume() {
      stop();
      render();
      if (!doc.hidden && win.Date.now() < LAUNCH_TIME) interval = win.setInterval(render, 1000);
    }
    doc.addEventListener('visibilitychange', resume);
    win.addEventListener('pagehide', stop);
    win.addEventListener('pageshow', resume);
    resume();
  }
  return { LAUNCH_ISO, LAUNCH_TIME, REACHED, remaining, localTime, mount };
});
