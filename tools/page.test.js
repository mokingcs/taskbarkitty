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

    const tabs = [...nav.querySelectorAll('button')].map((b) => b.getBoundingClientRect()), strip = document.querySelector('footer').getBoundingClientRect(), sight = main.getBoundingClientRect();
    check(tabs.every((b) => b.left >= 0 && b.right <= innerWidth && b.bottom <= innerHeight) && [...nav.querySelectorAll('button')].every((b) => b.scrollWidth <= b.clientWidth), 'every page is in sight in the menu');
    check(strip.top >= sight.bottom - 1 && strip.bottom <= innerHeight + 1, 'the version lies over nothing');

    kitty.show('timer');
    check(main.querySelectorAll('.week strong').length === 7 && main.querySelectorAll('.today').length === 1, 'with the bars of this week');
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

    // the two of you, and your friends
    kitty.show('bond');
    check(main.querySelector('h1').textContent === 'You and Loewie' || main.querySelector('h1').textContent.startsWith('You and '), 'shows how close you are');
    check([...main.querySelectorAll('[role=progressbar]')].every((e) => e.getAttribute('aria-label') && +e.getAttribute('aria-valuenow') <= +e.getAttribute('aria-valuemax')), 'with bars that say what they are');
    check(S.bond.wishes.length === 3 && S.bond.wishes.every(([text]) => main.textContent.includes(text)), 'with the wishes for today');
    find('Pet him').click(); check(last() === 'play\npet' && document.querySelectorAll('.heart').length === 3, 'pets, with hearts');
    find('Send Sam a treat').click(); check(last() === 'treat\nsam' && main.textContent.includes('You sent 9 treats and got 7'), 'counts treats between friends');
    tell({ bond: { ...S.bond, needs: [['Food', 5]], mood: 'Would like some attention' } }); check(main.textContent.includes('Food5%'), 'shows what is needed');
    tell({ on: S.on.filter((s) => s !== 'Care') }); check(!main.textContent.includes('Wishes for today'), 'not when you leave that off'); find('Switch it on').click(); check(last() === 'switch\nCare\n1', 'and can be switched on');

    check(Object.keys(VIEWS).every((v) => { kitty.show(v); return !main.textContent.includes('[object'); }), 'shows no page half made');

    // a postcard of the week
    const rest = sessions; tell({ running: false, name: 'Loewie' }); kitty.show('stats');
    find('Make a postcard').click(); check(main.querySelector('canvas').getAttribute('aria-label').startsWith('Postcard: ') && fits(), 'makes a postcard');
    const drawn = async () => { await paint(); return sheet.toDataURL(); }, colourful = await drawn();
    find('Show subjects').click(); const plain = await drawn(); check(plain !== colourful && find('Show subjects').getAttribute('aria-pressed') === 'false', 'with or without subjects');
    const words = document.getElementById('greeting'); words.focus(); words.value = 'Hello <b>there</b>, exams are nearly over!!!'; words.dispatchEvent(new Event('input')); tell({ fish: 77 });
    check(document.activeElement.id === 'greeting' && document.activeElement.value.startsWith('Hello <b>') && await drawn() !== plain, 'says what you type, and leaves your typing alone');
    find('Copy the postcard').click(); for (let i = 0; i < 40 && !last().startsWith('postcard'); i++) await new Promise((r) => setTimeout(r, 50));
    check(last().startsWith('postcard\ncopy\niVBOR'), 'copies it'); find('Save as a picture\u2026').click(); for (let i = 0; i < 40 && !last().startsWith('postcard\nsave'); i++) await new Promise((r) => setTimeout(r, 50));
    check(last().startsWith('postcard\nsave\niVBOR'), 'and saves it');
    kitty.sessions([]); check(main.querySelector('canvas').getAttribute('aria-label').includes('a quiet week'), 'a week without studying is a quiet one'); kitty.sessions(rest);
    find('Back to stats').click(); check(!main.querySelector('canvas') && find('Make a postcard'), 'and goes back');

    // finds of each season, spare ones, and the shop
    tell({ counts: S.counts.map((n, i) => i === 0 ? 4 : i === 12 ? 1 : 0), spares: 3, season: 0, missing: 13 }); kitty.show('finds');
    check([...main.querySelectorAll('h2')].slice(0, 5).map((e) => e.textContent).join() === 'All year,Winter,Spring,Summer,Autumn' && main.textContent.includes('found 2 of 24') && fits(), 'finds go by season, this one first');
    check([...main.querySelectorAll('.finds button')].filter((b) => !b.disabled).length === 2 && main.textContent.includes('hasn\u2019t found yet'), 'and what is missing stays a secret');
    find('Swap 3').click(); check(last() === 'swap', 'swaps spare ones'); tell({ spares: 2, missing: 0 }); check(find('Swap 3').disabled && main.textContent.includes('become a golden fish'), 'not when there are too few');
    const shelf = S.shop; tell({ fish: 5, shop: shelf.map((w) => [w[0], w[1], w[2], w[2] === 0, w[2] === 0]) }); kitty.show('shop');
    check(main.querySelectorAll('.ware').length === shelf.length && things.shop.length === shelf.length && things.shop.every((p) => p.startsWith('data:')) && fits(), 'the shop has a picture of everything');
    check(find('Buy Rainbow yarn for 15 fish').disabled && !find('Buy Blue yarn for 5 fish').disabled, 'sells what you have fish for');
    find('Buy Blue yarn for 5 fish').click(); check(last() === 'buy\n1', 'buys'); tell({ shop: S.shop.map((w, i) => i === 1 ? [w[0], w[1], w[2], true, false] : w) }); find('Use Blue yarn').click(); check(last() === 'use\n1', 'and uses it');
    tell({ hats: S.hats.map((h, i) => i > 6 ? null : h) }); kitty.show('looks'); check(main.textContent.includes('more in the fish shop') && !main.textContent.includes('null') && !find('Crown'), 'hats you don\u2019t have yet are not there');
    tell({ running: false, question: null, rest: 0, last: { minutes: 30, fish: 1, find: 13, goal: 'x', subject: 'Maths', reply: 'You finished <b>x</b>', proud: '10 hours of Maths!' } }); kitty.show('timer');
    check(main.textContent.includes('You finished <b>x</b>') && main.textContent.includes('10 hours of Maths!') && fits(), 'says something nice when you finish'); tell({ last: null });

    // the first time
    const usual = { name: S.name, subjects: S.subjects, room: S.room };
    tell({ welcome: true, name: '', subjects: [], running: false });
    check(main.textContent.includes('Hi! I just moved in.') && fits(), 'says hello the first time');
    const hello = document.getElementById('hello'); hello.value = 'Miso'; hello.dispatchEvent(new Event('input')); find('Next').click();
    check(last() === 'name\nMiso' && main.textContent.includes('What are you studying?') && fits(), 'takes a name');
    const first = document.getElementById('first'); first.value = 'Maths'; first.dispatchEvent(new Event('input')); find('Next').click();
    check(last() === 'subject\nMaths' && fits(), 'and a subject, also when you forget to press Add');
    find('Look after me').click(); check(/^switch\nCare\n[01]$/.test(last()), 'asks how you want it');
    find('Let\u2019s go').click(); check(messages.slice(-2).join() === 'welcomed,view\ntimer' && view === 'timer', 'and goes to the timer');
    tell({ welcome: true }); check(view === 'timer', 'only once'); tell({ welcome: false, last: null, rest: 0, ...usual });

    // the keyboard stays where it was
    find('Countdown').focus(); find('Countdown').click(); check(document.activeElement === find('Countdown'), 'a button you press keeps the keyboard');
    tell({ fish: 12 }); check(document.activeElement === find('Countdown'), 'also when news comes in');

    kitty.show('friends');
    check(last() === 'view\nfriends' && main.querySelector('h1').textContent === '2 friends are studying' && main.querySelectorAll('main img').length >= 4, 'shows your friends and their cats');
    find('Send Sam a treat').click(); check(last() === 'treat\nsam', 'sends a treat');
    tell({ counts: S.counts.map((n, i) => i === 3 ? 2 : i === 4 ? 1 : i === 12 ? 5 : 0), room: { ...S.room, finds: 12 } });
    find('Give Alex a find').click(); check(main.querySelectorAll('.finds button').length === 1 && main.textContent.includes('Acorn \u00d7 2') && fits(), 'offers the spare finds that the server knows');
    find('Give Alex this: Acorn').click(); check(last() === 'gift\nalex\n3' && !main.querySelector('.finds'), 'gives one to a friend');
    tell({ room: { ...S.room, finds: 0 } }); check(!find('Give Alex a find'), 'but not through an older server'); tell({ room: { ...S.room, finds: 24 } });
    find('Nudge Alex').click(); check(last() === 'nudge\nalex' && !find('Nudge Sam'), 'nudges, but nobody who is studying');
    find('This week').click();
    check(main.textContent.includes('Matt (you)') && main.querySelectorAll('img[alt="Most time"]').length === 1, 'has a leaderboard with one crown');
    find('Hide the leaderboard').click(); check(last() === 'switch\nLeaderboard\n0', 'which you can hide');
    const shown = S.on; tell({ on: S.on.filter((s) => s !== 'Leaderboard') }); check(!main.textContent.includes('Leaderboard') && !main.querySelector('img[alt="Most time"]') && find('Send Sam a treat') && fits(), 'and then only your friends are there');
    kitty.show('settings'); check(find('Leaderboard').getAttribute('aria-checked') === 'false', 'it is switched off under Settings'); find('Leaderboard').click(); check(last() === 'switch\nLeaderboard\n1', 'and comes back from there');
    tell({ on: shown }); kitty.show('friends'); check(!!find('Hide the leaderboard'), 'where it was');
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

    kitty.show('bond');
    find('Give a treat').click(); check(last() === 'play\ntreat', 'feeds and plays without a mouse');
    tell({ on: [...S.on, 'Calm'] }); check(!find('Roll a ball of yarn') && find('Pet him'), 'a calm cat runs after nothing');
    kitty.sessions([[S.today, 'Maths', 50, '', 0, '10:00']]); kitty.show('stats'); find('Save as a file\u2026').click(); check(last() === 'csv', 'saves your time as a file');
    tell({ on: [...S.on, 'SecondCat'] }); kitty.show('looks'); find('Party, second cat').click(); check(last() === 'hat2\n6' && fits(), 'the second cat has a hat of its own');
    kitty.show('settings'); find('Choose keys').click();
    const press = (set) => dispatchEvent(new KeyboardEvent('keydown', { cancelable: true, ...set }));
    press({ key: 'Control', code: 'ControlLeft', ctrlKey: true }); check(find('Cancel'), 'waits for the whole shortcut');
    press({ key: 's', code: 'KeyS', keyCode: 83, ctrlKey: true, altKey: true }); check(last() === 'shortcut\n3\nKeyS\n83' && find('Choose keys'), 'and passes it on');
    find('Choose keys').click(); const before = messages.length; press({ key: 'Escape', code: 'Escape' }); check(messages.length === before && find('Choose keys'), 'Escape leaves it as it was');
    const foot = document.querySelector('footer'), on = [...new Set([...S.on, 'AutoUpdate'])];
    tell({ on, version: '1.2.3', update: 'latest' }); check(foot.querySelector('span').textContent === 'Version 1.2.3 · Up to date', 'says which version it is, and that it is the latest');
    const spot = foot.getBoundingClientRect(); check(innerWidth - spot.right < 30 && innerHeight - spot.bottom < 30 && spot.left >= 0, 'at the bottom right');
    tell({ on, update: 'ready' }); check(foot.textContent.includes('Update ready'), 'or that there is a new one');
    tell({ on, update: '' }); check(foot.textContent.includes('Not checked'), 'and never claims to be up to date before it knows');
    tell({ on: on.filter((s) => s !== 'AutoUpdate'), update: 'latest' }); check(foot.textContent.includes('Updates are off'), 'nor when it no longer looks');
    const now = find('Check for updates now'), at = now.getBoundingClientRect();
    check(document.elementFromPoint(at.left + at.width / 2, at.top + at.height / 2) === now, 'the button to look for updates can be clicked');
    now.click(); check(last() === 'update', 'and looks, also when that is switched off');
    tell({ update: 'checking' }); check(now.disabled && foot.textContent.includes('Checking') && find('Check for updates now') === now, 'once at a time');
    tell({ update: 'latest' }); check(!now.disabled && foot.textContent.includes('Up to date'), 'and says what it found');
    tell({ update: 'ready' }); check(now.hidden && !now.offsetWidth, 'there is nothing to look for once an update is ready');

    // rounds, to-dos and exams
    const type = (id, value, what = 'input') => { const e = document.getElementById(id); e.value = value; e.dispatchEvent(new Event(what)); };
    tell({ running: false, last: null, rest: 0, plan: null, question: null, subjects: ['Maths', 'French'], subject: '', rounds: [4, 25, 5, 15], todos: [['t/1', 'Maths', '<b>Read</b>']], exams: [['Maths', stamp(plus(new Date(), 1))]] });
    kitty.show('timer'); find('Rounds').click(); type('round0', 3, 'change'); type('round2', 99, 'change'); check(document.getElementById('round2').value === '60' && fits(), 'rounds fit, and have a longest break');
    find('Start Maths').click(); check(last().startsWith('rounds\n3\n25\n60\n15\nMaths\n'), 'starts rounds');
    check(main.textContent.includes('Exam in 1 day, ') && main.textContent.includes('1 to do'), 'says when the exam is, and what there is to do');
    document.getElementById('foldMaths').click(); check(main.textContent.includes('<b>Read</b>') && !main.querySelector('b') && fits(), 'opens a subject, and a to-do is never markup');
    type('todo', 'Exercise 4'); find('Add to the list').click(); check(last() === 'todo\nMaths\nExercise 4', 'adds something to do');
    find('Start on <b>Read</b>').click(); check(last() === 'rounds\n3\n25\n60\n15\nMaths\n<b>Read</b>', 'starts with it as the goal');
    main.querySelector('input[type=checkbox]').dispatchEvent(new Event('change')); check(last() === 'todone\nt/1', 'ticks it off');
    type('exam', '2027-06-01'); find('Set the day of the exam').click(); check(last() === 'exam\nMaths\n2027-06-01', 'sets an exam'); find('No exam').click(); check(last() === 'exam\nMaths\n', 'or none');
    check([...main.querySelectorAll('button, input, select')].every((e) => e.textContent.trim() || e.getAttribute('aria-label') || e.labels && e.labels.length), 'all of it has a name');
    tell({ exams: [['Maths', stamp(plus(new Date(), -1))]] }); check(!main.textContent.includes('Exam in') && !main.textContent.includes('-1'), 'an exam that is over is gone');
    tell({ rest: Date.now() + 200000, plan: { round: 2, of: 4, rest: 5, more: true } }); check(main.textContent.includes('Then round 3 of 4'), 'says what comes after the break');
    find('Start the next round').click(); check(last() === 'endbreak', 'skips it'); find('Stop here').click(); check(last() === 'stoprounds', 'or stops');
    tell({ rest: 0, plan: null, last: { minutes: 91, fish: 3, find: 1, goal: '', subject: 'Maths', until: 30, left: Date.now() - 3600000 } });
    const offer = [...document.querySelectorAll('button')].find((e) => e.textContent.startsWith('I stopped at')); offer.click(); check(last() === 'until' && offer.textContent.includes('(30 min)'), 'offers when you stopped');
    tell({ last: null });

    // nothing you do is lost when news comes in halfway
    const wait = (ms) => new Promise((r) => setTimeout(r, ms));
    kitty.show('timer'); find('Countdown').click();
    let box = document.getElementById('minutes'); box.focus(); box.value = '7'; box.dispatchEvent(new Event('input', { bubbles: true })); tell({ fish: 9 });
    check(document.getElementById('minutes') === box && box.value === '7', 'news leaves the number you are typing alone');
    const go = find('Start Maths'); go.dispatchEvent(new Event('pointerdown', { bubbles: true })); box.dispatchEvent(new Event('change')); tell({ fish: 10 });
    check(go.isConnected, 'and the button under your mouse'); dispatchEvent(new Event('pointerup')); go.click(); check(last().startsWith('start\n7\nMaths'), 'which then starts with that number');
    await wait(50); check(!go.isConnected && document.getElementById('minutes').value === '7', 'and the page catches up');
    box = document.getElementById('minutes'); box.value = '9'; box.dispatchEvent(new Event('input', { bubbles: true })); find('Start Maths').click(); check(last().startsWith('start\n9\n'), 'also when you go straight to the button');
    box = document.getElementById('minutes'); box.value = '11'; box.dispatchEvent(new Event('input', { bubbles: true })); tell({ fish: 11 }); await wait(5200); check(document.getElementById('minutes') !== box && document.getElementById('minutes').value === '11', 'and a number you leave there is used');

    // putting a session right
    kitty.sessions([[S.today, 'Maths', 50, '', 0, '10:00', 's/1']]); kitty.show('stats'); find('Day').click(); find('Change Maths from 10:00').click(); type('fix', 35); type('fixof', 'French', 'change');
    check(fits(), 'the row to change it fits'); find('Save').click(); check(last() === 'correct\ns/1\n35\nFrench', 'corrects a session');
    find('Change Maths from 10:00').click(); find('Remove').click(); check(last() === 'remove\ns/1\n1', 'removes one'); find('Put it back').click(); check(last() === 'remove\ns/1\n0', 'and puts it back');
    find('Add one you forgot').click(); type('addat', '09:15'); type('addfor', 45); check(fits(), 'the row to add one fits'); find('Add').click(); check(last() === 'log\n' + S.today + '\n09:15\n45\nMaths', 'adds one you forgot');

    // everybody together
    const all = [...new Set([...S.on, 'Shown'])];
    tell({ on: all, room: { open: true, trouble: null, newer: true, me: 'Matt', goal: 10, minutes: 300, friends: [], parties: [{ id: 'p1', from: '<i>Sam', start: Date.now() + 90000, minutes: 50, who: ['Noor'], in: false }] } });
    kitty.show('friends'); find('Join <i>Sam').click(); check(last().startsWith('join\np1\n') && !main.querySelector('i') && /Starts in 1:\d\d/.test(main.textContent) && fits(), 'joins a friend');
    find('Study together for 25 minutes').click(); check(last() === 'together\n25\nMaths', 'asks others');
    check(main.querySelector('[role=progressbar]').getAttribute('aria-valuenow') === '300' && main.textContent.includes('5 h of 10 h together'), 'shows how far all of you are');
    type('hours', '20', 'change'); check(last() === 'goal\n20', 'sets the goal');
    tell({ on: all.filter((s) => s !== 'Shown') }); check(main.textContent.includes('don\u2019t see that you study'), 'says that you are unseen');
    tell({ on: all, room: { ...S.room, newer: false } }); check(!main.querySelector('[role=progressbar]') && main.textContent.includes('older one'), 'an older server can do less');
    kitty.show('settings'); find('Show friends when I study').click(); check(last() === 'switch\nShown\n0', 'can be switched off');
    type('noise', '1', 'change'); check(last() === 'noise\n1', 'chooses a sound'); tell({ noise: 1 }); type('loud', '65', 'change'); check(last() === 'loud\n65' && fits(), 'and how loud');

    kitty.show('settings');
    find('Sounds').click(); check(/^switch\nSounds\n[01]$/.test(last()), 'flips a switch');
    tell({ quiet: [1, 22, 7, true] });
    const until = document.getElementById('quiet2'); until.value = 9; until.dispatchEvent(new Event('change'));
    check(last() === 'quiet\n1\n22\n9\n1', 'sets the quiet hours');
  } catch (e) { said.push('FAIL: ' + (e && e.stack || e)); }
  document.body.replaceChildren(el('pre', { id: 'result' }, said.join('\n') + '\n' + (said.some((s) => s.startsWith('FAIL')) ? 'PAGE FAILED' : 'PAGE PASSED')));
})();
