// Clicks through her window in a real browser. tools/test-page.sh puts this behind the sample page that tools/Preview makes.
(async () => {
  const said = [], messages = [];
  window.sent = (text) => messages.push(text);
  addEventListener('error', (e) => said.push('FAIL: ' + e.message));
  const check = (ok, what) => said.push((ok ? 'ok: ' : 'FAIL: ') + what);
  const find = (text, tag = 'button') => [...document.querySelectorAll(tag)].find((e) => e.textContent.trim() === text || e.getAttribute('aria-label') === text);
  const last = () => messages[messages.length - 1];
  const tell = (change) => kitty.state({ ...S, ...change });
  const fits = () => [...document.querySelectorAll('main .b, main .f')].every((e) => e.tagName === 'INPUT' || e.tagName === 'SELECT' || e.scrollWidth <= e.clientWidth + 1) && main.scrollWidth <= main.clientWidth + 1;
  try {
    await document.fonts.ready;
    check(document.fonts.check('16px Nunito'), 'has its own lettering');
    for (const [v, name] of Object.entries(VIEWS)) {
      find(name).click();
      check(find(name).getAttribute('aria-current') === 'page' && main.textContent.length > 50 && fits(), name + ' opens, and fits ' + innerWidth + ' wide');
      check([...main.querySelectorAll('button, input, select')].every((e) => e.textContent.trim() || e.getAttribute('aria-label') || e.labels && e.labels.length), name + ' has a name on everything you can use');
    }

    kitty.show('timer');
    const time = main.querySelector('.big').textContent;
    check(/^0:4\d:\d\d$/.test(time), 'the stopwatch runs: ' + time);
    await new Promise((r) => setTimeout(r, 1300));
    check(main.querySelector('.big').textContent !== time, 'and goes on by itself');
    find('Stop').click(); check(last() === 'stop', 'stops');
    tell({ started: Date.now() - 24.5 * 60000, length: 25 });
    check(/^0:00:(30|29)$/.test(main.querySelector('.big').textContent), 'counts down');
    tell({ started: Date.now() - 400 * 60000, length: 0 });
    check(main.querySelector('.big').textContent === '3:00:00', 'counts no further than 3 hours');

    tell({ running: false, last: null });
    find('Countdown').click(); find('50 min').click();
    const goal = document.getElementById('goal'); goal.focus(); goal.value = 'Chapter\n3 <i>'; goal.dispatchEvent(new Event('input'));
    tell({ fish: 3 });
    check(document.activeElement.id === 'goal' && document.activeElement.value.includes('<i>'), 'news from outside leaves your typing alone');
    find('Start French').click(); check(last().startsWith('start\n50\nFrench\nChapter'), 'starts a countdown for a subject');
    tell({ subjects: ['<img src=x onerror=alert(1)>', ...S.subjects] });
    check(!main.querySelector('img[src=x]') && main.textContent.includes('<img src=x'), 'a subject is never markup');

    tell({ last: { minutes: 25, fish: 1, find: 3, goal: 'Chapter 3', subject: 'French' }, question: 'Did you finish it?', answers: ['Yes', 'Partly', 'Not yet'], rest: Date.now() + 300000 });
    find('Partly').click(); check(last() === 'answer\n1', 'asks how it went, and passes it on');
    find('End the break').click(); check(last() === 'endbreak', 'ends the break');

    // a week that is known by heart
    const monday = plus(day(S.today), -((day(S.today).getDay() + 6) % 7));
    kitty.sessions([[stamp(plus(monday, -7)), 'Maths', 100, '', 0, '10:00'], [stamp(monday), 'Maths', 50, '', 0, '10:00'], [stamp(monday), '', 15, '', 0, '12:00'], [stamp(plus(monday, 6)), 'French', 30, '', 0, '10:00']]);
    kitty.show('stats'); find('Week').click();
    check(main.querySelector('h1').textContent === '1 h 35 min this week' && main.textContent.includes('Without a subject 15 min'), 'adds up the week');
    find('Earlier').click(); check(main.querySelector('h1').textContent === '1 h 40 min last week', 'and the one before');
    for (const r of ['Day', 'Month']) { find(r).click(); for (let i = 0; i < 14; i++) find('Earlier').click(); check(main.querySelector('h1').textContent.startsWith('Nothing ') && find('Later').disabled === false, r + ' goes back as far as you like'); }

    tell({ female: false }); kitty.show('looks');
    check(main.textContent.includes('His looks'), 'a he is a he');
    find('Female').click(); check(last() === 'female\n1', 'can be a she');
    tell({ female: true, name: '', counts: S.counts.map(() => 0) });
    check(Object.keys(VIEWS).every((v) => { kitty.show(v); return !/\b(he|him|his)\b/i.test(main.textContent); }), 'and is one everywhere');
    tell({ female: false });
    check(Object.keys(VIEWS).every((v) => { kitty.show(v); return !/\b(she|her|hers)\b/i.test(main.textContent.replace('You are ', '')); }), 'or a he');

    kitty.show('friends');
    check(last() === 'view\nfriends' && main.querySelector('h1').textContent === '2 friends are studying' && main.querySelectorAll('main img').length >= 4, 'shows your friends and their cats');
    find('Send Sam a treat').click(); check(last() === 'treat\nsam', 'sends a treat');
    find('Nudge Alex').click(); check(last() === 'nudge\nalex' && !find('Nudge Sam'), 'nudges, but nobody who is studying');
    find('This week').click();
    check(main.textContent.includes('Matt (you)') && main.querySelectorAll('img[alt="Most time"]').length === 1, 'has a leaderboard with one crown');
    tell({ room: { ...S.room, friends: S.room.friends.map((f, i) => ({ ...f, name: '<b>' + i, subject: '<i>x', studying: i === 0, started: Date.now() - 1000 })) } });
    check(main.querySelector('h1').textContent === '1 friend is studying' && !main.querySelector('b, i') && main.textContent.includes('<b>0'), 'their names are never markup');
    find('Today').click(); tell({ room: { ...S.room, friends: S.room.friends.map((f) => ({ ...f, today: 0, studying: false })) } }); kitty.sessions([]);
    check(main.textContent.includes('Nobody is studying right now') && main.textContent.includes('gets the crown'), 'nobody has to be ashamed of an empty day');
    tell({ room: { ...S.room, open: false, trouble: 'Too old.' } }); check(main.textContent.includes('Too old.'), 'says why there are none');
    tell({ room: null });
    const link = document.getElementById('server'); link.value = 'https://a/#b'; link.dispatchEvent(new Event('input')); find('Join').click();
    check(last() === 'server\nhttps://a/#b', 'takes a link');

    kitty.show('looks');
    const slider = document.getElementById('size');
    slider.dispatchEvent(new Event('pointerdown', { bubbles: true })); slider.value = 13; slider.dispatchEvent(new Event('input'));
    check(last() === 'size\n13' && document.getElementById('percent').textContent === '163%', 'the size is a slider');
    tell({ size: 13 }); check(document.getElementById('size') === slider, 'which stays in your hand while you drag it');
    dispatchEvent(new Event('pointerup')); check(document.getElementById('size') !== slider && document.getElementById('size').value === '13', 'and is up to date when you let go');

    kitty.show('settings');
    find('Sounds').click(); check(/^switch\nSounds\n[01]$/.test(last()), 'flips a switch');
    tell({ quiet: [1, 22, 7, true] });
    const until = document.getElementById('quiet2'); until.value = 9; until.dispatchEvent(new Event('change'));
    check(last() === 'quiet\n1\n22\n9\n1', 'sets the quiet hours');
  } catch (e) { said.push('FAIL: ' + (e && e.stack || e)); }
  document.body.replaceChildren(el('pre', { id: 'result' }, said.join('\n') + '\n' + (said.some((s) => s.startsWith('FAIL')) ? 'PAGE FAILED' : 'PAGE PASSED')));
})();
