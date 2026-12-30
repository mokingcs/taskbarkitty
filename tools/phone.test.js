// A made-up server for the page on a phone, and a few clicks through it. tools/test-phone.sh puts this in front of the page's own script.
{
  const server = { running: false, started: 0, length: 0, subject: '', longest: 180, today: 398, week: 398, cat: 'Loewie', look: 'Ginger', hat: 1, subjects: [{ name: 'Maths', today: 236, place: 0 }, { name: 'French', today: 0, place: 2 }, { name: 'History', today: 125, place: 3 }, { name: '<img src=x>', today: 0, place: 1 }], friends: [{ name: 'Sam', subject: 'Thesis', started: Date.now() - 67 * 60000 }] };
  const asked = [], said = [];
  // A made-up push service: the real one is somewhere else, and needs https.
  let bell = null; const worker = { pushManager: { getSubscription: async () => bell, subscribe: async (how) => bell = { endpoint: 'https://fcm.googleapis.com/x', how, unsubscribe: async () => { bell = null; } } } }, kept = {};
  server.alerts = 'BAAB'; Object.defineProperty(navigator, 'serviceWorker', { value: { register: async () => worker, ready: Promise.resolve(worker), getRegistration: async () => worker } });
  Object.defineProperty(window, 'caches', { value: { open: async () => ({ put: async (name, answer) => { kept[name] = await answer.json(); } }), delete: async () => delete kept.alert } });
  let allowed = 'default'; Object.defineProperty(window, 'Notification', { value: { get permission() { return allowed; }, requestPermission: async () => allowed } });
  if (location.hash === '#running') Object.assign(server, { running: true, started: Date.now() - 600000, length: 25, subject: 'Maths' });
  window.fetch = async (url, { body }) => {
    const [, word, length, subject] = body.split('\n'); asked.push(body.split('\n').slice(1).join(','));
    if (word === 'start') Object.assign(server, { running: true, started: Date.now(), length: +length, subject });
    if (word === 'stop') server.running = false;
    return { ok: true, status: 200, json: async () => ({ ...server, now: Date.now() }) };
  };
  if (location.hash === '#test') addEventListener('load', async () => {
    const check = (ok, what) => said.push((ok ? 'ok: ' : 'FAIL: ') + what), wait = () => new Promise((r) => setTimeout(r, 100));
    const find = (text) => [...document.querySelectorAll('button')].find((e) => (e.getAttribute('aria-label') || e.textContent).split(', ')[0] === text);
    const whole = () => !/\[object|undefined|NaN/.test(document.querySelector('main').textContent);
    try {
      await wait();
      check(whole() && find('Start Maths'), 'shows a button for every subject');
      check(find('Start <img src=x>') && !document.querySelector('img[src=x]'), 'a subject is never markup');
      check(document.querySelector('main').textContent.includes('Sam'), 'shows who is studying');
      check(find('Start Maths').textContent.includes('3 h 56 min') && find('Start French').textContent.includes('Not yet'), 'shows the time for each');
      check(document.querySelectorAll('.day div').length === 3, 'and in the bar, with what had no subject');
      const sitting = document.querySelector('img');
      check(/look=Ginger&hat=1&asleep=0/.test(sitting.src), 'shows your own cat');
      find('25 min').click(); check(document.querySelector('img') === sitting, 'which does not blink');
      check(document.documentElement.scrollWidth <= innerWidth, 'fits');
      find('Start Maths').click(); await wait();

      check(asked.includes('start,25,Maths') && whole() && /^0:2[45]:\d\d$/.test(document.querySelector('.big').textContent), 'starts a countdown');
      check(/asleep=1/.test(document.querySelector('img').src) && document.querySelector('main').textContent.includes('Loewie is asleep'), 'and the cat goes to sleep');
      find('Stop').click(); await wait();
      check(asked.includes('stop') && find('Start Maths'), 'stops');
      const box = document.getElementById('new'); box.value = 'Art'; box.dispatchEvent(new Event('input')); find('Start').click(); await wait();
      check(asked.includes('start,25,Art'), 'starts something else');
      const alert = () => find('Alert when the time is up');
      allowed = 'denied'; alert().click(); await wait(); check(!bell && document.querySelector('main').textContent.includes('doesn\u2019t let me'), 'says so when alerts are not allowed');
      allowed = 'granted'; alert().click(); await wait(); await wait();
      check(asked.includes('alert,https://fcm.googleapis.com/x') && alert().getAttribute('aria-pressed') === 'true' && bell.how.userVisibleOnly && document.documentElement.scrollWidth <= innerWidth, 'an alert when the time is up');
      check(kept.alert.cat === 'Loewie' && kept.alert.home === location.href, 'with the words kept on the phone');
      alert().click(); await wait(); await wait(); check(asked.includes('quiet,https://fcm.googleapis.com/x') && !bell && !kept.alert && alert().getAttribute('aria-pressed') === 'false', 'which can be switched off');
      check(JSON.parse(decodeURIComponent(document.querySelector('link[rel=manifest]').href.split(',').slice(1).join(','))).start_url === location.href, 'opens with your key from the home screen');
    } catch (e) { check(false, e.message); }
    const pre = document.createElement('pre'); pre.id = 'result';
    pre.textContent = said.join('\n') + '\n' + (said.some((s) => s.startsWith('FAIL')) ? 'PHONE FAILED' : 'PHONE PASSED');
    document.body.append(pre);
  });
}
