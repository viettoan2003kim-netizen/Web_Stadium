/* =========================================================
   PitchHub Voice Assistant — Staff
   Web Speech API, vi-VN. Hoạt động trên Chrome/Edge/Cốc Cốc.
   ========================================================= */
(function () {
    'use strict';

    const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
    const ttsOK = 'speechSynthesis' in window;

    // ----- Trạng thái -----
    const state = {
        listening: false,
        pending: null,        // hành động đang chờ xác nhận
        rec: null,
        lastFinalAt: 0
    };

    // ----- Từ điển số tiếng Việt (tới 99) -----
    const VN_DIGIT = {
        'không':0,'lẻ':0,'linh':0,
        'một':1,'mốt':1,'hai':2,'ba':3,'bốn':4,'tư':4,
        'năm':5,'lăm':5,'sáu':6,'bảy':7,'bẩy':7,'tám':8,'chín':9,'mười':10
    };
    const VN_TENS = {'hai mươi':20,'ba mươi':30,'bốn mươi':40,'năm mươi':50,
                     'sáu mươi':60,'bảy mươi':70,'tám mươi':80,'chín mươi':90};

    function parseNum(text) {
        if (!text) return null;
        text = text.toLowerCase().trim();
        // 1. Arabic numerals first (most reliable)
        const m = text.match(/\b(\d{1,3})\b/);
        if (m) return parseInt(m[0], 10);
        // 2. Compound VN: "hai mươi mốt" etc
        for (const t of Object.keys(VN_TENS)) {
            if (text.includes(t)) {
                let n = VN_TENS[t];
                // Check ones place after the tens
                const after = text.split(t)[1] || '';
                const u = after.match(/^\s+(mốt|hai|ba|bốn|tư|lăm|năm|sáu|bảy|tám|chín)\b/);
                if (u) n += VN_DIGIT[u[1]];
                return n;
            }
        }
        // 3. "mười X" → 10-19
        const mh = text.match(/\bmười(?:\s+(một|hai|ba|bốn|năm|lăm|sáu|bảy|tám|chín))?\b/);
        if (mh) return mh[1] ? 10 + VN_DIGIT[mh[1]] : 10;
        // 4. Single digit word
        for (const k of Object.keys(VN_DIGIT).sort((a,b) => b.length - a.length)) {
            const re = new RegExp('\\b' + k + '\\b');
            if (re.test(text)) return VN_DIGIT[k];
        }
        return null;
    }

    // ----- Chuẩn hoá transcript: xử lý lẫn EN-VN, biến thể đánh máy bằng giọng nói -----
    function normalize(s) {
        return s.toLowerCase()
            // Check-in/out — nhiều biến thể ASR ghi
            .replace(/check\s*[-_]?\s*in/gi, 'checkin')
            .replace(/chếch\s*in/gi, 'checkin')
            .replace(/chét\s*in/gi, 'checkin')
            .replace(/sét\s*in/gi, 'checkin')
            .replace(/check\s*[-_]?\s*out/gi, 'checkout')
            .replace(/chếch\s*out/gi, 'checkout')
            .replace(/chét\s*out/gi, 'checkout')
            .replace(/sét\s*out/gi, 'checkout')
            // No-show
            .replace(/no\s*[-_]?\s*show/gi, 'noshow')
            .replace(/nô\s*sô/gi, 'noshow')
            .replace(/no\s*chao/gi, 'noshow')
            .replace(/nô\s*chao/gi, 'noshow')
            // POS
            .replace(/\bp\s*o\s*s\b/gi, 'pos')
            .replace(/pê\s*ô\s*ét/gi, 'pos')
            .replace(/\bpos\b/gi, 'pos')
            // Re-check
            .replace(/re\s*[-_]?\s*check/gi, 'recheck')
            .replace(/rê\s*chếch/gi, 'recheck')
            // Số đơn — biến thể "đơn so 1", "don 1", "đơn số 1"
            .replace(/đơn\s+so\s+/gi, 'đơn số ')
            .replace(/don\s+so\s+/gi, 'đơn số ')
            .replace(/\bdon\b/gi, 'đơn')
            // Dấu câu / khoảng trắng
            .replace(/[?.,!;:"()]/g, '')
            .replace(/\s+/g, ' ')
            .trim();
    }

    // ----- Quick command tooltip — hiện khi vừa bật mic, auto-hide 5s -----
    function showQuickCommands() {
        let qc = document.getElementById('sv-quick');
        if (!qc) {
            qc = document.createElement('div');
            qc.id = 'sv-quick';
            qc.className = 'sv-quick';
            qc.innerHTML = `
                <div class="svq-head">
                    🎤 <b>Nói gì bây giờ?</b>
                    <span class="svq-close" onclick="this.parentElement.parentElement.classList.remove('show')">×</span>
                </div>
                <div class="svq-grp"><b style="color:#28a745">✅ Check-in:</b> "đón đơn 1" · "check in đơn 2"</div>
                <div class="svq-grp"><b style="color:#8E44AD">✓ Check-out:</b> "thu tiền đơn 3" · "kết thúc đơn 4"</div>
                <div class="svq-grp"><b style="color:#fd7e14">🛒 POS:</b> "thêm dịch vụ đơn 3" · "bán cho đơn 3"</div>
                <div class="svq-grp"><b style="color:#28a745">📞 Gọi:</b> "gọi đơn 1" · "alo đơn 2"</div>
                <div class="svq-grp"><b style="color:#6c757d">❌ No-show:</b> "vắng đơn 1" · "khách bùng đơn 1"</div>
                <div class="svq-grp"><b style="color:#0d6efd">🧭 Điều hướng:</b> "mở chốt ca" · "về dashboard"</div>
                <div class="svq-grp"><b style="color:var(--green)">💬 Trả lời:</b> "có" · "không" · "ok"</div>
                <div class="svq-grp" style="text-align:center;color:var(--muted);margin-top:6px">
                    Nói <b>"giúp"</b> để xem đầy đủ
                </div>
            `;
            document.body.appendChild(qc);
        }
        qc.classList.add('show');
        clearTimeout(window._svQuickTimer);
        window._svQuickTimer = setTimeout(() => qc.classList.remove('show'), 7000);
    }

    // ----- Regex patterns cho từng hành động (nhiều cách diễn đạt) -----
    // Hỗ trợ các câu khẩu ngữ tiếng Việt thường gặp
    const PATTERNS = {
        // Check-in: đón khách / nhận khách / xác nhận đến
        checkin:  /\b(checkin|đón|nhận khách|nhận đơn|khách đến|đến rồi|tới rồi|vào sân|vô sân|xác nhận|cho vào|cho vô)\b/,
        // Check-out: kết thúc / thu tiền / ra sân
        checkout: /\b(checkout|thu tiền|tính tiền|kết thúc|kết|ra sân|xong rồi|hoàn thành|tất toán|đóng đơn|đóng sổ)\b/,
        // No-show: vắng / bùng
        noshow:   /\b(noshow|vắng|không đến|không tới|bùng|bùng sân|huỷ|hủy|cancel)\b/,
        // Re-check: khách đến muộn vẫn nhận
        recheck:  /\b(recheck|muộn|trễ|vẫn nhận|nhận lại|chấp nhận)\b/,
        // Call: gọi điện
        call:     /\b(gọi|gọi điện|alo|alô|điện|phone|liên hệ|liên lạc|gọi cho)\b/,
        // POS / thêm dịch vụ
        pos:      /\b(pos|bán|thêm dịch vụ|thêm hàng|thêm món|thêm nước|đặt thêm|order)\b/,
        // Sự cố / báo cáo
        sucoNav:  /\b(sự cố|sự cô|báo cáo|báo lỗi|hỏng|sự kiện)\b/,
    };

    // ----- Parser lệnh -----
    function parseCommand(raw) {
        const s = normalize(raw);

        // ===== Confirm / Cancel (cho modal) =====
        if (/^(có|đúng|ok|okay|okela|được|xác nhận|yes|đồng ý|ừ|ờ|đồng ý)$/i.test(s)) return { type: 'confirm' };
        if (/^(không|hông|huỷ|hủy|bỏ|cancel|no|sai|từ chối|thôi)$/i.test(s)) return { type: 'cancel' };

        // ===== Lệnh tắt mic =====
        if (/\b(tắt mic|tắt thoại|đóng mic|tắt voice|stop|dừng|stop listening|im đi)\b/i.test(s)) {
            return { type: 'stop' };
        }

        // ===== Help =====
        if (/\b(giúp|help|hướng dẫn|trợ giúp|làm sao|how)\b/i.test(s)) return { type: 'help' };

        // ===== Điều hướng =====
        if (/\b(về|đến|qua|mở|trở lại|trở về|back to|hiển thị).*(dashboard|ca trực|trang chủ|home|chính)\b/i.test(s)
            || /^(dashboard|ca trực|home|trang chủ)$/i.test(s)) {
            return { type: 'nav', target: '/Staff' };
        }
        if (/\b(mở|đến|qua|hiển thị).*(checkin|check in|tra cứu|tìm đơn)\b/i.test(s)
            || /^(checkin)$/i.test(s)) {
            return { type: 'nav', target: '/Staff/CheckIn' };
        }
        if (/(mở|đến|qua|báo|hiển thị).*sự cố/i.test(s) || /\bsự cố\b/i.test(s) && /^(.*(mở|qua|báo))/i.test(s)) {
            return { type: 'nav', target: '/Staff/SuCo' };
        }
        if (/\b(mở|qua|đến|tới|sang|hiển thị)\s+(chốt ca|kết ca|đối soát|cuối ca|chot ca)\b/i.test(s)
            || /^(chốt ca|kết ca|đối soát|chot ca)$/i.test(s)
            || /\b(chốt ca|kết ca|đối soát cuối)\b/i.test(s)) {
            return { type: 'nav', target: '/Staff/ChotCa' };
        }

        // ===== Action có số đơn =====
        const stt = parseNum(s);
        if (stt != null && stt > 0) {
            for (const [action, re] of Object.entries(PATTERNS)) {
                if (action === 'sucoNav') continue;
                if (re.test(s)) return { type: 'act', action, stt };
            }
        }

        // ===== Hành động không cần số (mặc định đơn 1 nếu chỉ có 1 đơn quá giờ) =====
        // Ví dụ: "Gọi khách trễ" — tự động lấy đơn đầu tiên trong Quá giờ
        if (/khách (trễ|muộn|chưa đến)/i.test(s) || /trễ.*(check.?in|gọi)/i.test(s)) {
            const card = document.querySelector('.staff-card.sc-quagio[data-stt]');
            if (card) {
                const cardStt = parseInt(card.dataset.stt, 10);
                if (/gọi/i.test(s)) return { type: 'act', action: 'call', stt: cardStt };
                if (/noshow|vắng/i.test(s)) return { type: 'act', action: 'noshow', stt: cardStt };
                return { type: 'act', action: 'recheck', stt: cardStt };
            }
        }

        return null;
    }

    // ----- Gemini AI Fallback -----
    // Khi regex không hiểu, gọi backend (proxy đến Gemini) để parse câu lệnh tự nhiên.
    async function parseWithAI(raw) {
        try {
            const res = await fetch('/Staff/VoiceParse', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ text: raw })
            });
            if (!res.ok) return null;
            const data = await res.json();
            if (!data || !data.action) return null;

            // Map kết quả AI → format command
            const a = data.action;
            if (a === 'confirm') return { type: 'confirm' };
            if (a === 'cancel')  return { type: 'cancel' };
            if (a === 'stop')    return { type: 'stop' };
            if (a === 'help')    return { type: 'help' };
            if (a === 'navigate' && data.target) return { type: 'nav', target: data.target };
            if (['checkin','checkout','noshow','recheck','call','pos'].includes(a) && data.stt) {
                return { type: 'act', action: a, stt: data.stt };
            }
            return null;
        } catch (e) {
            console.warn('AI parse fail', e);
            return null;
        }
    }

    // ----- Tìm card + execute -----
    function findCard(stt) {
        return document.querySelector(`[data-stt="${stt}"]`);
    }
    function actionLabel(a) {
        return { checkin:'Check-in', checkout:'Check-out', pos:'POS',
                 noshow:'No-show', call:'Gọi khách', recheck:'Re-check' }[a] || a;
    }
    function actionAvailable(card, action) {
        return !!card.querySelector(`[data-action="${action}"]`);
    }
    function executeAction(card, action) {
        const el = card.querySelector(`[data-action="${action}"]`);
        if (!el) return false;
        // Nếu là <a href> (gọi điện, POS link) → click trực tiếp
        if (el.tagName === 'A') {
            el.click();
            return true;
        }
        // Nếu là <button> trong form → submit form bỏ qua confirm
        const form = el.closest('form');
        if (form) {
            form.submit();
            return true;
        }
        el.click();
        return true;
    }

    // ----- UI helpers -----
    const $ = (sel) => document.querySelector(sel);
    function showTranscript(text, partial) {
        const el = $('#sv-transcript');
        if (!el) return;
        el.textContent = text;
        el.dataset.partial = partial ? '1' : '0';
        el.style.opacity = text ? '1' : '0';
    }
    function showModal(title, sub, onYes, onNo) {
        const m = $('#sv-modal');
        $('#sv-modal-title').innerHTML = title;
        $('#sv-modal-sub').innerHTML = sub;
        m.classList.add('show');
        m.dataset.open = '1';
        state.pending = { onYes, onNo };
        speak(title);
    }
    function closeModal() {
        const m = $('#sv-modal');
        m.classList.remove('show');
        m.dataset.open = '0';
        state.pending = null;
    }
    function flash(text, type) {
        const f = $('#sv-flash');
        f.textContent = text;
        f.className = 'sv-flash sv-flash-' + (type || 'info') + ' show';
        clearTimeout(window._svFlashTo);
        window._svFlashTo = setTimeout(() => f.className = 'sv-flash', 2400);
    }
    function speak(text) {
        if (!ttsOK) return;
        try {
            const u = new SpeechSynthesisUtterance(text);
            u.lang = 'vi-VN'; u.rate = 1.1; u.pitch = 1;
            speechSynthesis.cancel();
            speechSynthesis.speak(u);
        } catch (e) {}
    }

    // ----- Xử lý lệnh -----
    function handle(cmd, raw) {
        if (!cmd) {
            flash('🤔 Không hiểu lệnh: "' + raw + '"', 'error');
            return;
        }

        // Confirm/Cancel cho modal
        if (state.pending) {
            if (cmd.type === 'confirm') { const cb = state.pending.onYes; closeModal(); cb && cb(); return; }
            if (cmd.type === 'cancel')  { const cb = state.pending.onNo;  closeModal(); cb && cb(); return; }
        }

        if (cmd.type === 'stop') { stopListening(); flash('🔇 Đã tắt mic', 'info'); return; }
        if (cmd.type === 'help') {
            showModal('🎤 Lệnh giọng nói — Cheat Sheet',
                `<div style="text-align:left;font-size:13px;line-height:1.7;max-height:60vh;overflow:auto">
                  <div style="color:var(--green);font-weight:700;margin-top:4px">📋 Điều hướng</div>
                  • "mở dashboard" / "về ca trực" / "trang chính"<br>
                  • "mở check-in" / "tìm đơn"<br>
                  • "báo sự cố"<br>
                  • "chốt ca" / "đối soát" / "kết ca"<br><br>

                  <div style="color:#28a745;font-weight:700">✅ Check-in (đón khách)</div>
                  • "check-in đơn <b>1</b>" / "đón đơn 2" / "khách số 3 đến rồi"<br>
                  • "nhận đơn năm" / "cho vào sân đơn 4"<br><br>

                  <div style="color:#8E44AD;font-weight:700">✓ Check-out (thu tiền)</div>
                  • "check-out đơn <b>1</b>" / "thu tiền đơn 2"<br>
                  • "kết thúc đơn 3" / "tính tiền đơn 4"<br>
                  • "ra sân đơn 5" / "hoàn thành đơn 6"<br><br>

                  <div style="color:#6c757d;font-weight:700">❌ No-show (vắng)</div>
                  • "no-show đơn <b>1</b>" / "vắng đơn 2"<br>
                  • "khách bùng đơn 3" / "không đến đơn 4"<br><br>

                  <div style="color:#fd7e14;font-weight:700">🛒 POS (thêm dịch vụ)</div>
                  • "POS đơn <b>1</b>" / "bán cho đơn 2"<br>
                  • "thêm dịch vụ đơn 3" / "đặt thêm đơn 4"<br><br>

                  <div style="color:#28a745;font-weight:700">📞 Gọi khách</div>
                  • "gọi đơn <b>1</b>" / "alo đơn 2" / "điện cho đơn 3"<br>
                  • "gọi khách trễ" (auto chọn đơn đầu Quá giờ)<br><br>

                  <div style="color:#ffc107;font-weight:700">🔄 Re-check (khách đến muộn)</div>
                  • "re-check đơn 1" / "khách muộn đơn 2"<br>
                  • "đến muộn nhận đơn 3"<br><br>

                  <div style="color:var(--green);font-weight:700">💬 Trả lời modal</div>
                  • Xác nhận: "có" / "đúng" / "ok" / "đồng ý"<br>
                  • Huỷ: "không" / "huỷ" / "thôi"<br><br>

                  <div style="color:#dc3545;font-weight:700">🔇 Tắt mic</div>
                  • "tắt mic" / "dừng" / "stop"<br><br>

                  <div style="background:rgba(13,110,253,.1);padding:8px 10px;border-radius:8px;border-left:3px solid #0d6efd;margin-top:8px">
                    🤖 <b>Số đơn</b> đọc được: "một", "hai", "ba"…"chín", "mười", "mười một"…"hai mươi", và số Arabic "1, 2, 3…".<br>
                    Nếu nói câu tự nhiên không khớp mẫu, hệ thống sẽ <b>fallback dùng AI Gemini</b> để hiểu.
                  </div>
                </div>`,
                null, null);
            $('#sv-modal-yes').textContent = 'Đã hiểu';
            $('#sv-modal-no').style.display = 'none';
            return;
        }

        if (cmd.type === 'nav') {
            showModal(
                '🧭 Điều hướng',
                `Mở trang <b>${cmd.target}</b>?`,
                () => { window.location.href = cmd.target; },
                () => flash('Đã huỷ', 'info')
            );
            return;
        }

        if (cmd.type === 'act') {
            const card = findCard(cmd.stt);
            if (!card) {
                flash('❌ Không thấy đơn số ' + cmd.stt, 'error');
                speak('Không thấy đơn số ' + cmd.stt);
                return;
            }
            if (!actionAvailable(card, cmd.action)) {
                flash(`⚠️ Đơn ${cmd.stt} không có hành động "${actionLabel(cmd.action)}"`, 'warn');
                speak(`Đơn ${cmd.stt} không thể ${actionLabel(cmd.action)}`);
                return;
            }
            const khach = card.dataset.khach || 'khách';
            const ma = card.dataset.ma || '';
            showModal(
                `🎯 ${actionLabel(cmd.action)} đơn số ${cmd.stt}`,
                `Khách: <b>${khach}</b>${ma ? ' &mdash; <code style="color:var(--green)">' + ma + '</code>' : ''}<br>
                 Nói <b>"Có"</b> để xác nhận hoặc <b>"Không"</b> để huỷ.`,
                () => {
                    flash('✅ Đang thực hiện ' + actionLabel(cmd.action) + ' đơn ' + cmd.stt, 'success');
                    executeAction(card, cmd.action);
                },
                () => flash('Đã huỷ', 'info')
            );
            return;
        }
    }

    // ----- SpeechRecognition lifecycle -----
    function startListening() {
        if (!SR) {
            flash('❌ Trình duyệt không hỗ trợ Voice (cần Chrome/Edge/Cốc Cốc)', 'error');
            return;
        }
        if (state.listening) return;
        const rec = new SR();
        rec.lang = 'vi-VN';                 // chính: tiếng Việt
        rec.continuous = true;
        rec.interimResults = true;
        rec.maxAlternatives = 5;            // nhiều phương án hơn → match tốt hơn cho VN + EN mix

        rec.onstart = () => {
            state.listening = true;
            document.body.classList.add('sv-on');
            showQuickCommands();             // hiện tooltip mẫu lệnh khi bắt đầu nghe
            flash('🎤 Đang nghe… nói "giúp" để xem tất cả lệnh', 'info');
        };
        rec.onerror = (e) => {
            console.warn('voice err', e);
            if (e.error === 'not-allowed') {
                flash('❌ Bị từ chối quyền truy cập mic', 'error');
                stopListening();
            } else if (e.error === 'no-speech') {
                // Im lặng quá lâu — không phải lỗi, chỉ restart
            } else if (e.error === 'audio-capture') {
                flash('❌ Không thấy mic — kiểm tra thiết bị', 'error');
            }
        };
        rec.onend = () => {
            // Tự khởi động lại để continuous
            if (state.listening) {
                try { rec.start(); } catch (e) {}
            }
        };
        rec.onresult = async (ev) => {
            let finalAlternatives = [], interim = '';
            for (let i = ev.resultIndex; i < ev.results.length; i++) {
                const r = ev.results[i];
                if (r.isFinal) {
                    // Lưu TẤT CẢ alternatives (tới maxAlternatives)
                    for (let j = 0; j < r.length; j++) finalAlternatives.push(r[j].transcript);
                } else {
                    interim += r[0].transcript;
                }
            }
            if (interim) showTranscript(interim, true);
            if (finalAlternatives.length) {
                const now = Date.now();
                if (now - state.lastFinalAt < 500) return;
                state.lastFinalAt = now;

                const primary = finalAlternatives[0];
                showTranscript(primary, false);

                // 1) Regex local — thử TẤT CẢ alternatives, pick câu nào match
                let cmd = null;
                let matchedText = primary;
                for (const alt of finalAlternatives) {
                    const c = parseCommand(alt);
                    if (c) { cmd = c; matchedText = alt; break; }
                }

                // 2) AI fallback dùng alternative chính
                if (!cmd) {
                    flash('🤖 AI đang phân tích…', 'info');
                    cmd = await parseWithAI(primary);
                    if (cmd) flash('🤖 AI đã hiểu', 'success');
                }

                handle(cmd, matchedText);
            }
        };

        state.rec = rec;
        try { rec.start(); } catch (e) { console.warn(e); }
    }
    function stopListening() {
        state.listening = false;
        document.body.classList.remove('sv-on');
        if (state.rec) { try { state.rec.stop(); } catch (e) {} state.rec = null; }
        showTranscript('', false);
    }
    function toggle() {
        if (state.listening) { stopListening(); flash('🔇 Đã tắt mic', 'info'); }
        else startListening();
    }

    // ----- Khởi tạo UI -----
    document.addEventListener('DOMContentLoaded', () => {
        const fab = $('#sv-fab');
        if (fab) fab.addEventListener('click', toggle);

        const yes = $('#sv-modal-yes');
        const no  = $('#sv-modal-no');
        if (yes) yes.addEventListener('click', () => {
            const cb = state.pending && state.pending.onYes;
            closeModal(); cb && cb();
        });
        if (no) no.addEventListener('click', () => {
            const cb = state.pending && state.pending.onNo;
            closeModal(); cb && cb();
        });
        document.addEventListener('keydown', (e) => {
            if (e.key === 'Escape' && $('#sv-modal').dataset.open === '1') {
                const cb = state.pending && state.pending.onNo;
                closeModal(); cb && cb();
            }
        });

        // Kiểm tra browser support
        if (!SR) {
            const fab = $('#sv-fab');
            if (fab) fab.style.display = 'none';
        }
    });

    // Expose for debug
    window.PitchVoice = { start: startListening, stop: stopListening, parseCommand };
})();
