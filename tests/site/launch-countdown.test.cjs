const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const countdown = require('../../site/launch-countdown.js');
const root = path.resolve(__dirname, '../..');

test('launch countdown uses the approved UTC instant', () => {
  assert.equal(countdown.LAUNCH_ISO, '2027-01-01T17:00:00Z');
  assert.equal(countdown.LAUNCH_TIME, Date.parse('2027-01-01T12:00:00-05:00'));
  assert.deepEqual(countdown.remaining(Date.parse('2026-12-31T16:59:59Z')),
    { reached: false, days: 1, hours: 0, minutes: 0, seconds: 1 });
});

test('fractional seconds never say zero before the deadline', () => {
  assert.equal(countdown.remaining(countdown.LAUNCH_TIME - 1).seconds, 1);
  assert.equal(countdown.remaining(countdown.LAUNCH_TIME - 1).reached, false);
  assert.deepEqual(countdown.remaining(countdown.LAUNCH_TIME),
    { reached: true, days: 0, hours: 0, minutes: 0, seconds: 0 });
});

test('past times clamp to zero and do not announce an active live network', () => {
  assert.deepEqual(countdown.remaining(countdown.LAUNCH_TIME + 86400000),
    { reached: true, days: 0, hours: 0, minutes: 0, seconds: 0 });
  assert.equal(countdown.REACHED, 'Launch time reached. Watch for the live-network announcement.');
  assert.doesNotMatch(countdown.REACHED, /network is live|start mining|live now/i);
  assert.equal(countdown.remaining(NaN), null);
});

test('days and units roll over without losing time', () => {
  assert.deepEqual(countdown.remaining(countdown.LAUNCH_TIME - 90061000),
    { reached: false, days: 1, hours: 1, minutes: 1, seconds: 1 });
  assert.equal(countdown.remaining(countdown.LAUNCH_TIME - 3600000).hours, 1);
  assert.equal(countdown.remaining(countdown.LAUNCH_TIME - 60000).minutes, 1);
});

test('local date labels account for time zones and date boundaries', () => {
  const format = timeZone => new Intl.DateTimeFormat('en-US', {
    timeZone, year:'numeric', month:'2-digit', day:'2-digit', hour:'2-digit', minute:'2-digit', hourCycle:'h23'
  });
  assert.equal(countdown.localTime(format('America/New_York')), '01/01/2027, 12:00');
  assert.equal(countdown.localTime(format('America/Los_Angeles')), '01/01/2027, 09:00');
  assert.equal(countdown.localTime(format('Asia/Tokyo')), '01/02/2027, 02:00');
});

test('each page has a static date, quiet timer, and versioned countdown assets', () => {
  const files = fs.readdirSync(path.join(root, 'site')).filter(x => x.endsWith('.html'));
  files.push('press-kit/index.html');
  for (const file of files) {
    const html = fs.readFileSync(path.join(root, 'site', file), 'utf8');
    assert.match(html, /datetime="2027-01-01T17:00:00Z"/, file);
    assert.match(html, /data-launch-countdown role="timer" aria-live="off" hidden/, file);
    assert.match(html, /launch-countdown\.js\?v=20261209/, file);
    assert.match(html, /launch-countdown\.css\?v=20261209/, file);
    assert.doesNotMatch(html, /class="launch-banner" role="status"/, file);
  }
});
