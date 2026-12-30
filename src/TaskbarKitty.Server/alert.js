// Shows that the time is up, also when the page is closed. The message itself is empty: what to say was left here by the page.
const left = async () => { const it = await (await caches.open('kitty')).match('alert'); return it ? it.json() : {}; };
addEventListener('install', () => skipWaiting());
addEventListener('push', (e) => e.waitUntil(left().catch(() => ({})).then(({ cat }) => registration.showNotification('Time is up', { body: 'Well done! Take a break with ' + (cat || 'your cat') + '.', icon: 'phone.png', tag: 'time' }))));
addEventListener('notificationclick', (e) => {
  e.notification.close();
  e.waitUntil((async () => {
    const [open] = await clients.matchAll({ type: 'window', includeUncontrolled: true });
    if (open) return open.focus();
    const { home } = await left();
    return clients.openWindow(home || './');
  })());
});
