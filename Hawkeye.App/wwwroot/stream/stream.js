// Hawkeye streamer mode: polls /state 10x a second, draws the meter and skill icons where they sit on the
// streamer's screen, scaled to the OBS source size. Countdowns run smoothly between polls.
(function () {
    'use strict';

    var stage = document.getElementById('stage');
    var state = null;
    var firstInstance = null;
    var receivedAt = 0;
    var meterEl = null;
    var rowEls = {};
    var iconEls = {};
    var SKULL = '<svg viewBox="0 0 16 16"><path fill-rule="evenodd" d="M8 1.6c-3.3 0-5.9 2.4-5.9 5.6 0 1.9.9 3.4 2.4 4.2v2.4h7v-2.4c1.5-.8 2.4-2.3 2.4-4.2 0-3.2-2.6-5.6-5.9-5.6zM5.6 9.5a1.45 1.45 0 1 0 0-2.9 1.45 1.45 0 0 0 0 2.9zm4.8 0a1.45 1.45 0 1 0 0-2.9 1.45 1.45 0 0 0 0 2.9z"/></svg>';

    function poll() {
        fetch('/state', { cache: 'no-store' })
            .then(function (r) { return r.json(); })
            .then(function (s) {
                // A new Hawkeye run (restart or update): reload so OBS gets the new page, not the one it cached.
                if (firstInstance && s.instance && s.instance !== firstInstance) { location.reload(); return; }
                if (!firstInstance) firstInstance = s.instance;
                state = s; receivedAt = performance.now();
            })
            .catch(function () { state = null; })
            .then(function () { setTimeout(poll, 100); });
    }

    function el(tag, cls, parent) {
        var e = document.createElement(tag);
        if (cls) e.className = cls;
        if (parent) parent.appendChild(e);
        return e;
    }

    function setText(e, t) { if (e.textContent !== t) e.textContent = t; }

    // ------------------------------------------------------------------ meter

    function buildMeter() {
        var shell = el('div', 'shell', stage);
        var logo = el('img', 'meter-logo', shell);
        logo.src = '/images/hawkeye-emblem.png';
        var meter = el('div', 'meter', shell);
        var head = el('div', 'meter-header', meter);
        shell._target = el('span', 'meter-target', head);
        shell._timer = el('span', 'meter-timer', head);
        shell._ping = el('span', 'meter-ping', head);   // v0.2.61: ping next to the timer
        var body = el('div', 'meter-body', meter);
        shell._rows = el('div', 'meter-rows', body);
        shell._pvp = el('div', 'meter-pvp', body);
        shell._pvp.innerHTML = '<div class="pvp-kda"><div><b class="k"></b><span>Kills</span></div><div><b class="d"></b><span>Deaths</span></div><div><b class="a"></b><span>Assists</span></div></div>' +
            '<div class="pvp-gain"><span>AP</span><b class="ap"></b></div><div class="pvp-gain"><span>Rank points</span><b class="rp"></b></div>' +
            '<div class="pvp-rank"><span class="st"></span><b class="nx"></b></div>';
        body.insertBefore(shell._pvp, shell._rows);
        shell._arena = el('div', 'meter-pvp meter-arena', body);
        body.insertBefore(shell._arena, shell._rows);
        shell._tab = el('div', 'meter-tab', shell);   // v0.2.61: FPS / CPU / RAM under the bottom-right corner
        return shell;
    }

    function esc(t) { return String(t).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; }); }

    // Arena view (v0.2.26): score, the enemies' names and ratings (no Defiance on stream, v0.2.45), wins and losses.
    function renderArena(box, a) {
        var html = '';
        if (a.battlefield) {   // v0.2.51: your kills and deaths in a battlefield
            html += '<div class="arena-score"><span>' + esc(a.battlefield.label) + '</span></div><div class="pvp-kda is-two"><div><b>' +
                a.battlefield.kills + '</b><span>Kills</span></div><div><b>' + a.battlefield.deaths + '</b><span>Deaths</span></div></div>';
        } else if (a.score) {
            var cls = a.result === 'Won' ? ' is-won' : a.result === 'Lost' ? ' is-lost' : '';
            html += '<div class="arena-score' + cls + '"><b>' + esc(a.score) + '</b>' + (a.result ? '<span>' + esc(a.result) + '</span>' : '') + '</div>';
            a.foes.forEach(function (f) {
                html += '<div class="arena-foe"><div class="foe-name"><span>' + esc(f.name) + '</span><small>' + esc(f.rating) + '</small></div></div>';
            });
        }
        html += '<div class="pvp-kda"><div><b>' + a.wins + '</b><span>Wins</span></div><div><b>' + a.losses + '</b><span>Losses</span></div><div><b>' +
            esc(a.change) + '</b><span>Rating</span></div></div><div class="pvp-gain"><span>Arena rating</span><b>' + esc(a.rating) + '</b></div>';
        if (box._html !== html) { box.innerHTML = html; box._html = html; }
    }

    function renderMeter(m) {
        if (!m) {
            if (meterEl) { meterEl.remove(); meterEl = null; rowEls = {}; }
            return;
        }
        if (!meterEl) meterEl = buildMeter();
        meterEl.style.left = m.left + 'px';
        meterEl.style.top = m.top + 'px';
        meterEl.style.width = m.width + 'px';
        meterEl.style.opacity = m.opacity;
        var shellClass = 'shell ' + (m.look || 'theme-monolith');
        if (meterEl.className.replace(' has-tab', '') !== shellClass) meterEl.className = shellClass;
        setText(meterEl._target, m.arena ? 'Arena' : m.pvp ? 'PvP' : m.target);
        setText(meterEl._timer, m.arena ? m.arena.time : m.pvp ? m.pvp.time : m.duration);
        meterEl._arena.style.display = m.arena ? '' : 'none';
        meterEl._pvp.style.display = m.pvp && !m.arena ? '' : 'none';
        meterEl._rows.style.display = m.pvp || m.arena ? 'none' : '';
        if (m.arena) renderArena(meterEl._arena, m.arena);
        if (m.pvp) {
            setText(meterEl._pvp.querySelector('.k'), String(m.pvp.kills));
            setText(meterEl._pvp.querySelector('.d'), String(m.pvp.deaths));
            setText(meterEl._pvp.querySelector('.a'), String(m.pvp.assists));
            setText(meterEl._pvp.querySelector('.ap'), m.pvp.ap);
            setText(meterEl._pvp.querySelector('.rp'), m.pvp.rank);
            meterEl._pvp.querySelector('.pvp-rank').style.display = m.pvp.standing ? '' : 'none';
            setText(meterEl._pvp.querySelector('.st'), m.pvp.standing || '');
            setText(meterEl._pvp.querySelector('.nx'), m.pvp.toNext || '');
        }
        meterEl._timer.className = 'meter-timer' + (m.fromHistory ? ' is-last' : '');

        var seen = {};
        m.rows.forEach(function (r, i) {
            seen[r.id] = true;
            var row = rowEls[r.id];
            if (!row) {
                row = el('div', 'meter-row');
                row._fill = el('div', 'meter-fill', row);
                row._icon = el('div', 'meter-icon', row);
                row._name = el('span', 'meter-name', row);
                row._cp = el('span', 'meter-cp', row);
                row._deaths = el('span', 'meter-deaths', row);
                row._total = el('span', 'meter-total', row);
                row._dps = el('span', 'meter-dps', row);
                rowEls[r.id] = row;
            }
            if (meterEl._rows.children[i] !== row) meterEl._rows.insertBefore(row, meterEl._rows.children[i] || null);
            row.className = 'meter-row' + (r.me ? ' is-me' : '');
            row._fill.style.width = r.bar + '%';
            row._icon.style.backgroundImage = "url('/images/classes/" + r.classId + ".png')";
            setText(row._name, r.name);
            setText(row._cp, m.showCp && r.cp ? r.cp : '');
            if (r.deaths > 0) {
                var html = SKULL + r.deaths;
                if (row._deaths.innerHTML !== html) row._deaths.innerHTML = html;
                row._deaths.style.display = '';
            } else {
                row._deaths.style.display = 'none';
            }
            setText(row._total, m.showTotals ? r.total : '');
            row._total.style.display = m.showTotals ? '' : 'none';
            var dpsHtml = r.dps.replace(/</g, '&lt;') + '<small>/s</small>';
            if (row._dps.innerHTML !== dpsHtml) row._dps.innerHTML = dpsHtml;
        });
        Object.keys(rowEls).forEach(function (id) {
            if (!seen[id]) { rowEls[id].remove(); delete rowEls[id]; }
        });

        // v0.2.61, as on the meter: the ping next to the timer, the rest (whichever are on) in the tab under the corner.
        function span(s) { return '<span class="' + s.css + '">' + s.text.replace(/</g, '&lt;') + '</span>'; }
        var ping = m.status.filter(function (s) { return s.css.indexOf('status-ping') === 0; })[0];
        var rest = m.status.filter(function (s) { return s.css.indexOf('status-ping') !== 0; });
        meterEl._ping.className = 'meter-ping ' + (ping ? ping.css : '');
        setText(meterEl._ping, ping ? ping.text : '');
        meterEl._ping.style.display = ping ? '' : 'none';
        var tabHtml = rest.map(span).join('');
        if (meterEl._tab.innerHTML !== tabHtml) meterEl._tab.innerHTML = tabHtml;
        meterEl._tab.style.display = tabHtml ? '' : 'none';
        meterEl.classList.toggle('has-tab', !!tabHtml);
    }

    // ------------------------------------------------------------------ skill icons

    function formatLeft(ms) {
        var s = Math.max(0, ms / 1000);
        if (s >= 60) return Math.ceil(s / 60) + 'm';
        if (s >= 2) return String(Math.ceil(s));     // whole seconds, like the game
        return s.toFixed(1);                          // one decimal in the last 2 s
    }

    var SVG = 'http://www.w3.org/2000/svg';

    // A buff's time left round its frame (v0.2.74, as BuildDrain in Views/TrackerIconWindow.cs): from 12 o'clock
    // clockwise, as long as the share still to go, on the 2 px border (the svg covers the border box).
    function drainPath(frac, size) {
        if (frac <= 0.001) return '';
        var lo = 1, hi = size - 1, c = size / 2, side = hi - lo;
        var pts = [[hi, lo], [hi, hi], [lo, hi], [lo, lo], [c, lo]];
        var left = Math.min(1, frac) * side * 4, x = c, y = lo, d = 'M' + x + ' ' + y;
        for (var i = 0; i < pts.length; i++) {
            var nx = pts[i][0], ny = pts[i][1], leg = Math.abs(nx - x) + Math.abs(ny - y);
            if (left >= leg) { d += ' L' + nx + ' ' + ny; left -= leg; x = nx; y = ny; continue; }
            d += ' L' + (x + (nx - x) / leg * left) + ' ' + (y + (ny - y) / leg * left);
            break;
        }
        return d;
    }

    // Charges (v0.2.74): one square per charge along the bottom, built once per count.
    function renderPips(e, max, have, recharging, prog) {
        var n = Math.min(8, Math.max(1, max));
        if (!e._pips || e._pips._n !== n) {
            if (e._pips) e._pips.remove();
            e._pips = el('div', 'pips', e);
            e._pips._n = n;
            e._pips._fills = [];
            for (var i = 0; i < n; i++) e._pips._fills.push(el('i', '', el('b', '', e._pips)));
        }
        e._pips.style.display = '';
        for (var j = 0; j < n; j++) {
            var f = e._pips._fills[j];
            var w = j < have ? 100 : (j === have && recharging ? prog * 100 : 0);
            f.style.width = w + '%';
            f.className = j < have ? '' : 'filling';
        }
    }

    function renderIcons(icons, elapsed) {
        var seen = {};
        icons.forEach(function (ic) {
            seen[ic.id] = true;
            var e = iconEls[ic.id];
            if (!e) {
                e = el('div', 'ic', stage);
                e._dim = el('div', 'dim', e);
                e._sweep = el('div', 'sweep', e);
                e._corner = el('div', 'corner', e);
                e._num = el('div', 'num', e);
                e._drain = document.createElementNS(SVG, 'svg');
                e._drain.setAttribute('class', 'drain');
                e._drainPath = document.createElementNS(SVG, 'path');
                e._drain.appendChild(e._drainPath);
                e.appendChild(e._drain);
                e._wasActive = false;
                e._flashUntil = 0;
                iconEls[ic.id] = e;
            }
            e.style.left = ic.left + 'px';
            e.style.top = ic.top + 'px';
            e.style.width = ic.size + 'px';
            e.style.height = ic.size + 'px';
            if (ic.icon && e._iconUrl !== ic.icon) {
                e._iconUrl = ic.icon;
                e.style.backgroundImage = "url('" + ic.icon + "')";
            }
            e._num.style.fontSize = Math.max(10, ic.size * 0.36) + 'px';

            var left = Math.max(0, ic.leftMs - elapsed);
            var active = left > 50;
            if (!ic.charges && e._pips) { e._pips.remove(); e._pips = null; e._have = undefined; }
            var frac = ic.totalMs > 0 ? Math.min(1, left / ic.totalMs) : 0;
            var now = performance.now();
            var cls = 'ic';

            if (ic.buff) {
                e._sweep.style.display = 'none';
                e._corner.style.display = '';
                if (active) {
                    var ending = left <= 3000;
                    cls += ' buff-up' + (ending ? ' ending' : '');
                    e._dim.style.display = 'none';
                    e._drain.style.display = '';
                    e._drain.setAttribute('viewBox', '0 0 ' + ic.size + ' ' + ic.size);
                    e._drainPath.setAttribute('d', drainPath(frac, ic.size));
                    setText(e._num, formatLeft(left));
                    e._num.className = 'num' + (ending ? ' warn' : '');
                } else {
                    cls += ' buff-down';
                    e._dim.style.display = '';
                    e._drain.style.display = 'none';
                    setText(e._num, '');
                }
            } else if (ic.charges) {
                // A skill with charges (v0.2.74, as RefreshCharges in Views/TrackerIconWindow.cs): square pips along
                // the bottom, lit = a use you have; the one coming back fills from the left. Some left: bright icon,
                // light sweep; none left: the normal cooldown look.
                var ch = ic.charges, have = ch.have, next = ch.nextMs - elapsed;
                if (have < ch.max && next <= 0) { have++; next += ch.rechargeMs; }
                var recharging = have < ch.max;
                var prog = recharging && ch.rechargeMs > 0 ? Math.min(1, Math.max(0, 1 - next / ch.rechargeMs)) : 1;
                e._dim.style.display = 'none';
                e._corner.style.display = 'none';
                e._drain.style.display = 'none';
                renderPips(e, ch.max, have, recharging, prog);
                if (e._have !== undefined && have > e._have) e._flashUntil = now + 700;
                e._have = have;
                if (recharging) {
                    cls += have === 0 ? ' cooling' : ' charging';
                    var donePct = prog * 100;
                    e._sweep.style.display = '';
                    e._sweep.style.background = 'conic-gradient(transparent 0 ' + donePct + '%, rgba(0,0,0,' + (have === 0 ? '0.71' : '0.31') + ') ' + donePct + '% 100%)';
                    setText(e._num, formatLeft(Math.max(0, next)));
                    e._num.className = 'num' + (have === 0 && next <= 2000 ? ' warn' : '');
                } else {
                    e._sweep.style.display = 'none';
                    setText(e._num, '');
                }
                if (now < e._flashUntil) cls += ' flash';
                active = false;
            } else {
                e._dim.style.display = 'none';
                e._corner.style.display = 'none';
                e._drain.style.display = 'none';
                if (e._wasActive && !active) e._flashUntil = now + 700;
                if (active) {
                    cls += ' cooling';
                    var elapsedPct = (1 - frac) * 100;
                    e._sweep.style.display = '';
                    // dark over what is still to go, bright part growing clockwise from 12 o'clock
                    e._sweep.style.background = 'conic-gradient(transparent 0 ' + elapsedPct + '%, rgba(0,0,0,0.71) ' + elapsedPct + '% 100%)';
                    setText(e._num, formatLeft(left));
                    e._num.className = 'num' + (left <= 2000 ? ' warn' : '');
                } else {
                    e._sweep.style.display = 'none';
                    setText(e._num, '');
                    if (now < e._flashUntil) cls += ' flash';
                }
            }
            e._wasActive = active;
            if (e.className !== cls) e.className = cls;
        });
        Object.keys(iconEls).forEach(function (id) {
            if (!seen[id]) { iconEls[id].remove(); delete iconEls[id]; }
        });
    }

    // ------------------------------------------------------------------ Hawkeye's own windows
    // Settings, History, Extras, combat analysis: pictures taken by Hawkeye ~4x a second (/window/<id>.png).
    // A new picture is loaded off-screen first and swapped in when ready, so nothing flickers.

    var winEls = {};

    function renderWindows(list) {
        var seen = {};
        list.forEach(function (w) {
            seen[w.id] = true;
            var e = winEls[w.id];
            if (!e) {
                e = el('img', 'win', stage);
                e._ver = -1;
                e._loading = -1;
                winEls[w.id] = e;
            }
            e.style.left = w.left + 'px';
            e.style.top = w.top + 'px';
            e.style.width = w.width + 'px';
            e.style.height = w.height + 'px';
            if (w.ver !== e._ver && w.ver !== e._loading) {
                e._loading = w.ver;
                var next = new Image();
                next.onload = function () { e.src = next.src; e._ver = w.ver; };
                next.src = '/window/' + w.id + '.png?v=' + w.ver;
            }
        });
        Object.keys(winEls).forEach(function (id) {
            if (!seen[id]) { winEls[id].remove(); delete winEls[id]; }
        });
    }

    // ------------------------------------------------------------------ Theostone alerts (v0.2.19, "Scope" style v0.2.23)
    // Drawn from /state.theo: in their own box at the streamer's spot, or over the meter, same look as on screen.

    var theoEl = null;

    function renderTheo(t) {
        if (!t || !t.items || !t.items.length) {
            if (theoEl) { theoEl.remove(); theoEl = null; }
            return;
        }
        var parent = t.where === 'meter' && meterEl ? meterEl.querySelector('.meter') : stage;
        if (!theoEl || theoEl.parentNode !== parent) {
            if (theoEl) theoEl.remove();
            theoEl = el('div', t.where === 'meter' ? 'theo-alerts' : 'theo-alerts theo-float', parent);
        }
        if (t.where !== 'meter') {
            theoEl.style.left = t.left + 'px';
            theoEl.style.top = t.top + 'px';
            theoEl.style.transform = 'scale(' + t.scale + ')';
        }
        // Built once per set of tiles; the fade, the ring and the debuff time left are then changed in place (v0.2.70),
        // so the tiles' fade-in is not replayed each time they move (the flicker the Shugo tile had).
        var html = t.items.map(function (p) {
            return '<div class="theo-alert ' + (p.yours ? 'is-yours' : 'is-on-you') + '">' +
                '<div class="theo-ring"><svg viewBox="0 0 44 44">' + (p.bar >= 0 ? '<circle class="bg" cx="22" cy="22" r="20"/>' : '') +
                '<circle class="arc" cx="22" cy="22" r="20" stroke-dasharray="125.66" transform="rotate(-90 22 22)"/>' +
                '</svg><img src="/images/hawkeye-emblem.png" alt=""></div>' +
                '<div class="theo-text"><span class="theo-tag">' + esc(p.tag) + '</span>' +
                '<span class="theo-name' + (p.grade >= 0 ? ' g' + p.grade : '') + '">' + esc(p.name) + '</span>' +
                '<span class="theo-num"><b class="theo-dmg"></b>' +
                (p.flags ? '<em class="theo-flag">' + esc(p.flags) + '</em>' : '') +
                (p.sub ? '<span class="theo-who">' + esc(p.sub) + '</span>' : '') + '</span></div></div>';
        }).join('');
        if (theoEl._html !== html) { theoEl.innerHTML = html; theoEl._html = html; }
        var tiles = theoEl.children;
        t.items.forEach(function (p, i) {
            if (!tiles[i]) return;
            var left = p.bar >= 0 ? Math.max(0, Math.min(1, p.bar / 100)) : 1;
            var arc = tiles[i].querySelector('.arc'), offset = (125.66 * (1 - left)).toFixed(2), fade = String(p.fade);
            if (arc.getAttribute('stroke-dashoffset') !== offset) arc.setAttribute('stroke-dashoffset', offset);
            if (tiles[i].style.opacity !== fade) tiles[i].style.opacity = fade;
            setText(tiles[i].querySelector('.theo-dmg'), p.amount);
        });
    }

    // The enemy Defiance box (v0.2.27 to v0.2.44) is no longer on the stream (v0.2.45): it shows only on your screen.

    // ------------------------------------------------------------------ Black Cloud Merchant card labels (v0.2.57)
    // Drawn from /state.shop: one label per pet card, at the same spot and in the same style as on screen.

    var shopEl = null;

    function renderShop(sh) {
        if (!sh || !sh.cards || !sh.cards.length) {
            if (shopEl) { shopEl.remove(); shopEl = null; }
            return;
        }
        if (!shopEl) shopEl = el('div', 'shop-cards', stage);
        var html = sh.cards.map(function (c) {
            return '<div class="shop-card is-' + esc(c.kind) + '" style="left:' + c.left + 'px;top:' + c.top + 'px;width:' + c.width +
                'px;font-size:' + (15.6 * sh.scale).toFixed(1) + 'px">' +
                '<b>' + esc(c.name) + '</b><span>' + esc(c.line) + '</span></div>';
        }).join('');
        if (shopEl._html !== html) { shopEl.innerHTML = html; shopEl._html = html; }
    }

    // ------------------------------------------------------------------ Event alerts (v0.2.68)
    // Drawn from /state.events: the Shugo Event and Cube nearby tiles, at the streamer's spot, in the Theostone look.

    var evEl = null;

    function renderEvents(ev) {
        if (!ev || !ev.items || !ev.items.length) {
            if (evEl) { evEl.remove(); evEl = null; }
            return;
        }
        if (!evEl) evEl = el('div', 'theo-alerts theo-float ev-alerts', stage);
        evEl.style.left = ev.left + 'px';
        evEl.style.top = ev.top + 'px';
        evEl.style.transform = 'scale(' + ev.scale + ')';
        // The tiles are built once and then only their countdown and ring change (v0.2.70). Until then the whole box was
        // rebuilt each time the countdown or ring moved (several times a second), and each rebuild replayed the tile's
        // fade-in, so the Shugo tile flickered on the stream (owner, 2026-12-16).
        var html = ev.items.map(function (t) {
            return '<div class="theo-alert ev-alert is-' + esc(t.kind) + '" style="--ev:' + esc(t.colour) + '">' +
                '<div class="theo-ring"><svg viewBox="0 0 44 44"><circle class="ev-bg" cx="22" cy="22" r="20"/>' +
                '<circle class="ev-arc" cx="22" cy="22" r="20" stroke-dasharray="125.66" transform="rotate(-90 22 22)"/>' +
                '</svg><span class="ev-glyph">' + esc(t.glyph) + '</span></div>' +
                '<div class="theo-text"><span class="theo-tag">' + esc(t.tag) + '</span>' +
                '<span class="theo-name">' + esc(t.word) + '</span>' +
                '<span class="theo-num"><b class="theo-dmg"></b></span></div></div>';
        }).join('');
        if (evEl._html !== html) { evEl.innerHTML = html; evEl._html = html; }
        var tiles = evEl.children;
        ev.items.forEach(function (t, i) {
            if (!tiles[i]) return;
            var f = Math.max(0, Math.min(1, t.fraction));
            var arc = tiles[i].querySelector('.ev-arc'), offset = (125.66 * (1 - f)).toFixed(2);
            if (arc.getAttribute('stroke-dashoffset') !== offset) arc.setAttribute('stroke-dashoffset', offset);
            setText(tiles[i].querySelector('.theo-dmg'), t.main);
        });
    }

    // ------------------------------------------------------------------ frame

    function frame() {
        if (state && state.screen) {
            var scale = window.innerWidth / state.screen.width;
            stage.style.width = state.screen.width + 'px';
            stage.style.height = state.screen.height + 'px';
            stage.style.transform = 'scale(' + scale + ')';
            renderMeter(state.meter);
            renderWindows(state.windows || []);
            renderIcons(state.icons || [], performance.now() - receivedAt);
            renderTheo(state.theo);
            renderShop(state.shop);
            renderEvents(state.events);
        } else {
            renderTheo(null);
            renderShop(null);
            renderEvents(null);
            renderMeter(null);
            renderWindows([]);
            renderIcons([], 0);
        }
        requestAnimationFrame(frame);
    }

    poll();
    requestAnimationFrame(frame);
})();
