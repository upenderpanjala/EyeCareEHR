/* ══════════════════════════════════════════════════════════════════════
   EyeCare EHR — Main Application JavaScript
   ══════════════════════════════════════════════════════════════════════ */

"use strict";

// ─── EyeCareApp Namespace ──────────────────────────────────────────────────
window.EyeCareApp = window.EyeCareApp || {};

const EC = window.EyeCareApp;

// ─── Configuration ─────────────────────────────────────────────────────────
EC.config = {
  autoSaveInterval: 8000,     // 8 seconds
  searchDebounce: 350,
  sessionWarningMinutes: 25,  // warn before 30-min timeout
  toastDuration: 5000
};

// ─── Initialization ────────────────────────────────────────────────────────
document.addEventListener('DOMContentLoaded', () => {
  EC.Theme.init();
  EC.Sidebar.init();
  EC.Toast.init();
  EC.PatientSearch.init();
  EC.SessionMonitor.init();

  // Initialize exam workspace if present
  if (document.getElementById('ec-exam-workspace')) {
    EC.Exam.init();
  }

  // Initialize calendar if present
  if (document.getElementById('ec-calendar')) {
    EC.Calendar.init();
  }

  // SignalR
  if (window.signalRConnString) {
    EC.Notifications.init();
  }
});

// ─── Theme (Dark/Light mode) ───────────────────────────────────────────────
EC.Theme = {
  init() {
    const saved = localStorage.getItem('ec-theme') || 'light';
    this.apply(saved);
    document.getElementById('btn-toggle-theme')?.addEventListener('click', () => this.toggle());
  },
  apply(theme) {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem('ec-theme', theme);
    const icon = document.querySelector('#btn-toggle-theme i');
    if (icon) icon.className = theme === 'dark' ? 'ti ti-sun' : 'ti ti-moon';
  },
  toggle() {
    const current = document.documentElement.getAttribute('data-theme');
    this.apply(current === 'dark' ? 'light' : 'dark');
  }
};

// ─── Sidebar ───────────────────────────────────────────────────────────────
EC.Sidebar = {
  init() {
    const collapsed = localStorage.getItem('ec-sidebar-collapsed') === 'true';
    if (collapsed) this.collapse(false);

    document.getElementById('btn-toggle-sidebar')?.addEventListener('click', () => this.toggle());
    document.getElementById('btn-mobile-menu')?.addEventListener('click', () => this.openMobile());

    // Highlight active nav item
    const path = window.location.pathname.toLowerCase();
    document.querySelectorAll('.ec-nav-item').forEach(item => {
      const href = (item.getAttribute('href') || '').toLowerCase();
      if (href && path.startsWith(href) && href !== '/') {
        item.classList.add('active');
      }
    });
  },
  toggle() {
    const sidebar = document.querySelector('.ec-sidebar');
    const main = document.querySelector('.ec-main');
    const collapsed = sidebar?.classList.toggle('collapsed');
    main?.classList.toggle('sidebar-collapsed', collapsed);
    localStorage.setItem('ec-sidebar-collapsed', collapsed);
  },
  collapse(save = true) {
    document.querySelector('.ec-sidebar')?.classList.add('collapsed');
    document.querySelector('.ec-main')?.classList.add('sidebar-collapsed');
    if (save) localStorage.setItem('ec-sidebar-collapsed', 'true');
  },
  openMobile() {
    document.querySelector('.ec-sidebar')?.classList.add('mobile-open');
  }
};

// ─── Toast Notifications ───────────────────────────────────────────────────
EC.Toast = {
  container: null,
  init() {
    this.container = document.getElementById('ec-toast-container');
    if (!this.container) {
      this.container = document.createElement('div');
      this.container.id = 'ec-toast-container';
      this.container.className = 'ec-toast-container';
      document.body.appendChild(this.container);
    }
    // Process server-side TempData toasts
    document.querySelectorAll('[data-toast]').forEach(el => {
      this.show(el.dataset.toast, el.dataset.toastType || 'success', el.dataset.toastMsg || '');
    });
  },
  show(title, type = 'info', message = '') {
    const icons = { success: 'ti-circle-check', danger: 'ti-alert-circle', warning: 'ti-alert-triangle', info: 'ti-info-circle' };
    const toast = document.createElement('div');
    toast.className = `ec-toast ${type}`;
    toast.innerHTML = `
      <i class="ti ${icons[type] || icons.info}" style="font-size:20px;color:var(--ec-${type === 'danger' ? 'danger' : type === 'success' ? 'success' : type === 'warning' ? 'warning' : 'info'})"></i>
      <div>
        <div style="font-weight:600;font-size:13px;">${title}</div>
        ${message ? `<div style="font-size:12px;color:var(--ec-text-muted);margin-top:2px;">${message}</div>` : ''}
      </div>
      <button onclick="this.closest('.ec-toast').remove()" style="margin-left:auto;background:none;border:none;color:var(--ec-text-muted);cursor:pointer;padding:0 0 0 8px;font-size:18px;">&times;</button>
    `;
    this.container.appendChild(toast);
    setTimeout(() => toast.remove(), EC.config.toastDuration);
  }
};

// ─── Patient Global Search ─────────────────────────────────────────────────
EC.PatientSearch = {
  init() {
    const input = document.getElementById('global-patient-search');
    const results = document.getElementById('global-search-results');
    if (!input || !results) return;

    let debounceTimer;

    input.addEventListener('input', () => {
      clearTimeout(debounceTimer);
      debounceTimer = setTimeout(() => this.search(input.value, results), EC.config.searchDebounce);
    });

    input.addEventListener('keydown', e => {
      if (e.key === 'Escape') { results.style.display = 'none'; input.blur(); }
    });

    document.addEventListener('click', e => {
      if (!input.contains(e.target) && !results.contains(e.target))
        results.style.display = 'none';
    });
  },

  async search(q, results) {
    if (q.length < 2) { results.style.display = 'none'; return; }
    try {
      const resp = await fetch(`/Patient/Search?q=${encodeURIComponent(q)}`);
      const data = await resp.json();
      if (data.length === 0) {
        results.innerHTML = '<div style="padding:12px 16px;font-size:13px;color:var(--ec-text-muted)">No patients found</div>';
      } else {
        results.innerHTML = data.map(p => `
          <a href="/Patient/Details/${p.id}" class="ec-search-result-item">
            <div style="font-weight:600;font-size:13px;">${p.fullName}</div>
            <div style="font-size:11px;color:var(--ec-text-muted);">MRN: ${p.mrn} &nbsp;·&nbsp; DOB: ${p.dob} &nbsp;·&nbsp; ${p.phone || ''}</div>
          </a>
        `).join('');
      }
      results.style.display = 'block';
    } catch { results.style.display = 'none'; }
  }
};

// ─── Exam Auto-Save ────────────────────────────────────────────────────────
EC.Exam = {
  noteId: null,
  connection: null,
  saveTimer: null,
  pendingChanges: {},
  isSaving: false,

  init() {
    this.noteId = document.getElementById('ec-exam-workspace')?.dataset.noteId;
    if (!this.noteId) return;

    this.setupAutoSave();
    this.setupSectionNav();
    this.setupVoiceRecording();
    this.setupICDSearch();
    this.setupCPTSearch();
    this.setupMacros();
    this.connectHub();
  },

  setupAutoSave() {
    // Track all form field changes
    document.querySelectorAll('.ec-exam-field').forEach(field => {
      const events = field.tagName === 'SELECT' ? ['change'] : ['input', 'change'];
      events.forEach(evt => {
        field.addEventListener(evt, () => {
          this.pendingChanges[field.name || field.id] = field.value;
          this.updateSaveIndicator('pending');
          this.scheduleAutoSave();
        });
      });
    });
  },

  scheduleAutoSave() {
    clearTimeout(this.saveTimer);
    this.saveTimer = setTimeout(() => this.autoSave(), EC.config.autoSaveInterval);
  },

  async autoSave() {
    if (this.isSaving || Object.keys(this.pendingChanges).length === 0) return;
    this.isSaving = true;
    this.updateSaveIndicator('saving');

    try {
      const payload = { noteId: this.noteId, changes: this.pendingChanges };
      const resp = await fetch('/Exam/AutoSave', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCSRFToken() },
        body: JSON.stringify(payload)
      });
      if (resp.ok) {
        this.pendingChanges = {};
        this.updateSaveIndicator('saved');
      }
    } catch {
      this.updateSaveIndicator('error');
    } finally {
      this.isSaving = false;
    }
  },

  updateSaveIndicator(state) {
    const el = document.getElementById('ec-autosave-indicator');
    if (!el) return;
    const states = {
      saved:   { text: 'Saved', icon: 'ti-check', cls: 'saved' },
      saving:  { text: 'Saving…', icon: 'ti-loader-2 spin', cls: 'saving' },
      pending: { text: 'Unsaved changes', icon: 'ti-dot', cls: '' },
      error:   { text: 'Save failed', icon: 'ti-alert-circle', cls: 'danger' }
    };
    const s = states[state] || states.pending;
    el.className = `ec-autosave ${s.cls}`;
    el.innerHTML = `<i class="ti ${s.icon}"></i><span>${s.text}</span>`;
  },

  setupSectionNav() {
    const navItems = document.querySelectorAll('.ec-exam-nav-item[data-section]');
    navItems.forEach(item => {
      item.addEventListener('click', () => {
        navItems.forEach(n => n.classList.remove('active'));
        item.classList.add('active');
        document.querySelectorAll('.ec-exam-section').forEach(s => s.style.display = 'none');
        const section = document.getElementById(`section-${item.dataset.section}`);
        if (section) { section.style.display = 'block'; section.scrollIntoView({ behavior: 'smooth', block: 'start' }); }
      });
    });
  },

  setupVoiceRecording() {
    const btn = document.getElementById('btn-voice-record');
    if (!btn || !('mediaDevices' in navigator)) return;

    let recorder, chunks = [], isRecording = false;

    btn.addEventListener('click', async () => {
      if (!isRecording) {
        try {
          const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
          recorder = new MediaRecorder(stream);
          recorder.ondataavailable = e => chunks.push(e.data);
          recorder.onstop = async () => {
            const blob = new Blob(chunks, { type: 'audio/webm' });
            chunks = [];
            await this.transcribeAudio(blob);
            stream.getTracks().forEach(t => t.stop());
          };
          recorder.start();
          isRecording = true;
          btn.innerHTML = '<i class="ti ti-player-stop-filled"></i> Stop';
          btn.classList.add('btn-danger');
        } catch { EC.Toast.show('Microphone access denied', 'danger'); }
      } else {
        recorder?.stop();
        isRecording = false;
        btn.innerHTML = '<i class="ti ti-microphone"></i> Voice';
        btn.classList.remove('btn-danger');
      }
    });
  },

  async transcribeAudio(blob) {
    EC.Toast.show('Transcribing audio…', 'info');
    const form = new FormData();
    form.append('audio', blob, 'voice.webm');
    try {
      const resp = await fetch('/Exam/TranscribeVoice', { method: 'POST', body: form });
      const data = await resp.json();
      if (data.success && data.text) {
        const hpiField = document.getElementById('HistoryOfPresentIllness');
        if (hpiField) { hpiField.value += (hpiField.value ? '\n' : '') + data.text; }
        EC.Toast.show('Voice note transcribed', 'success');
      }
    } catch { EC.Toast.show('Transcription failed', 'danger'); }
  },

  setupICDSearch() {
    const input = document.getElementById('icd-search');
    const results = document.getElementById('icd-results');
    if (!input) return;
    let timer;
    input.addEventListener('input', () => {
      clearTimeout(timer);
      timer = setTimeout(async () => {
        if (input.value.length < 2) return;
        const resp = await fetch(`/Exam/SearchICD?q=${encodeURIComponent(input.value)}`);
        const data = await resp.json();
        results.innerHTML = data.slice(0, 8).map(d => `
          <div class="icd-result-item" data-code="${d.code}" data-desc="${d.description}" onclick="EC.Exam.addDiagnosis('${d.code}','${d.description.replace(/'/g,"\\'")}')">
            <strong>${d.code}</strong> — ${d.description}
            <span class="ec-badge ec-badge-success" style="float:right">${Math.round(d.confidence * 100)}%</span>
          </div>
        `).join('');
        results.style.display = data.length ? 'block' : 'none';
      }, 350);
    });
  },

  async addDiagnosis(code, description) {
    const noteId = this.noteId;
    const resp = await fetch('/Exam/AddDiagnosis', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCSRFToken() },
      body: JSON.stringify({ clinicalNoteId: noteId, icd10Code: code, description })
    });
    const data = await resp.json();
    if (data.success) {
      document.getElementById('icd-search').value = '';
      document.getElementById('icd-results').style.display = 'none';
      addDiagnosisToUI(code, description, data.id);
      EC.Toast.show(`Diagnosis added: ${code}`, 'success');
    }
  },

  setupCPTSearch() {
    const input = document.getElementById('cpt-search');
    if (!input) return;
    let timer;
    input.addEventListener('input', () => {
      clearTimeout(timer);
      timer = setTimeout(async () => {
        if (input.value.length < 2) return;
        const resp = await fetch(`/Exam/SearchCPT?q=${encodeURIComponent(input.value)}`);
        const data = await resp.json();
        const results = document.getElementById('cpt-results');
        results.innerHTML = data.slice(0, 6).map(p => `
          <div class="cpt-result-item" onclick="addCPTToUI('${p.code}','${p.description.replace(/'/g,"\\'")}', ${p.suggestedFee})">
            <strong>${p.code}</strong> — ${p.description} <span style="float:right;color:var(--ec-success)">$${p.suggestedFee.toFixed(2)}</span>
          </div>
        `).join('');
        results.style.display = 'block';
      }, 350);
    });
  },

  setupMacros() {
    document.querySelectorAll('[data-macro]').forEach(btn => {
      btn.addEventListener('click', () => {
        const target = document.getElementById(btn.dataset.target);
        const macro = btn.dataset.macro;
        if (target) target.value = (target.value ? target.value + ' ' : '') + macro;
      });
    });
  },

  async generateAINote() {
    const btn = document.getElementById('btn-ai-generate');
    if (btn) { btn.disabled = true; btn.textContent = 'Generating…'; }
    try {
      const resp = await fetch('/Exam/GenerateAINote', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCSRFToken() },
        body: JSON.stringify(this.noteId)
      });
      const data = await resp.json();
      if (data.success && data.note) {
        document.getElementById('ai-generated-note').value = data.note;
        document.getElementById('ai-note-section').style.display = 'block';
        EC.Toast.show('AI note generated', 'success');
      }
    } catch { EC.Toast.show('AI generation failed', 'danger'); }
    finally { if (btn) { btn.disabled = false; btn.textContent = '✨ Generate AI Note'; } }
  },

  connectHub() {
    if (!window.signalRConnString) return;
    const noteId = this.noteId;
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/exam')
      .withAutomaticReconnect()
      .build();

    connection.on('FieldUpdated', data => {
      if (data.noteId !== noteId) return;
      const field = document.querySelector(`[name="${data.field}"],[id="${data.field}"]`);
      if (field && field !== document.activeElement) field.value = data.value;
    });

    connection.on('AINoteDone', data => {
      if (data.noteId !== noteId) return;
      document.getElementById('ai-generated-note').value = data.aiNote;
      document.getElementById('ai-note-section').style.display = 'block';
    });

    connection.start().then(() => connection.invoke('JoinExamRoom', noteId)).catch(console.error);
    this.connection = connection;
  }
};

// ─── Calendar ──────────────────────────────────────────────────────────────
EC.Calendar = {
  calendar: null,
  init() {
    if (typeof FullCalendar === 'undefined') return;
    const el = document.getElementById('ec-calendar');

    this.calendar = new FullCalendar.Calendar(el, {
      initialView: 'timeGridDay',
      headerToolbar: {
        left: 'prev,next today',
        center: 'title',
        right: 'dayGridMonth,timeGridWeek,timeGridDay'
      },
      slotMinTime: '07:00:00',
      slotMaxTime: '19:00:00',
      slotDuration: '00:15:00',
      height: 'calc(100vh - 200px)',
      nowIndicator: true,
      selectable: true,
      eventClick: info => this.onEventClick(info),
      select: info => this.onSlotSelect(info),
      eventSources: [{
        url: '/Appointment/GetAppointments',
        method: 'GET',
        extraParams: () => ({
          locationId: document.getElementById('filter-location')?.value || '',
          providerId: document.getElementById('filter-provider')?.value || ''
        })
      }],
      eventDidMount: info => {
        if (info.event.extendedProps.isRetinaInjection) {
          info.el.style.borderLeft = '3px solid #F68026';
        }
      }
    });

    this.calendar.render();

    // Refetch on filter change
    ['filter-location', 'filter-provider'].forEach(id => {
      document.getElementById(id)?.addEventListener('change', () => this.calendar.refetchEvents());
    });
  },

  onEventClick(info) {
    const props = info.event.extendedProps;
    showAppointmentModal({
      id: info.event.id,
      title: info.event.title,
      start: info.event.start,
      end: info.event.end,
      ...props
    });
  },

  onSlotSelect(info) {
    window.location.href = `/Appointment/Create?startTime=${encodeURIComponent(info.startStr)}`;
  }
};

// ─── SignalR Notifications ─────────────────────────────────────────────────
EC.Notifications = {
  connection: null,
  init() {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/notifications')
      .withAutomaticReconnect()
      .build();

    connection.on('Alert', data => {
      EC.Toast.show(data.title, data.severity || 'info', data.message);
      updateNotifBadge(1);
    });

    connection.on('PatientArrived', data => {
      EC.Toast.show('Patient Arrived', 'info', `Appointment ID: ${data.appointmentId}`);
      if (EC.Calendar.calendar) EC.Calendar.calendar.refetchEvents();
    });

    connection.on('AppointmentUpdated', () => {
      if (EC.Calendar.calendar) EC.Calendar.calendar.refetchEvents();
    });

    connection.start().catch(console.error);
    this.connection = connection;
  }
};

// ─── Session Monitor ───────────────────────────────────────────────────────
EC.SessionMonitor = {
  warningShown: false,
  init() {
    setInterval(() => this.check(), 60000); // check every minute
    document.addEventListener('click', () => this.resetActivity());
    document.addEventListener('keydown', () => this.resetActivity());
    this.lastActivity = Date.now();
  },
  resetActivity() { this.lastActivity = Date.now(); this.warningShown = false; },
  check() {
    const idle = (Date.now() - this.lastActivity) / 60000;
    if (idle >= EC.config.sessionWarningMinutes && !this.warningShown) {
      this.warningShown = true;
      showSessionWarning();
    }
  }
};

// ─── Helpers ───────────────────────────────────────────────────────────────
function getCSRFToken() {
  return document.querySelector('[name=__RequestVerificationToken]')?.value || '';
}

function updateNotifBadge(delta) {
  const badge = document.getElementById('notif-badge');
  if (!badge) return;
  const current = parseInt(badge.textContent) || 0;
  badge.textContent = current + delta;
  badge.style.display = 'flex';
}

function showSessionWarning() {
  EC.Toast.show('Session expiring soon', 'warning', 'You will be logged out in 5 minutes due to inactivity.');
}

function showAppointmentModal(data) {
  const modal = document.getElementById('appointment-modal');
  if (!modal) return;
  document.getElementById('modal-appt-title').textContent = data.title;
  document.getElementById('modal-appt-type').textContent = data.appointmentType || '';
  document.getElementById('modal-appt-status').textContent = data.status || '';
  document.getElementById('modal-appt-start').textContent = new Date(data.start).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  document.getElementById('modal-link-patient').href = `/Patient/Details/${data.patientId}`;
  document.getElementById('modal-link-checkin').href = `/Appointment/CheckIn?id=${data.id}`;
  document.getElementById('modal-link-exam').href = `/Exam/New?appointmentId=${data.id}&patientId=${data.patientId}`;
  new bootstrap.Modal(modal).show();
}

function addDiagnosisToUI(code, description, id) {
  const list = document.getElementById('diagnosis-list');
  if (!list) return;
  const row = document.createElement('div');
  row.className = 'ec-badge ec-badge-primary me-1 mb-1';
  row.dataset.id = id;
  row.innerHTML = `<strong>${code}</strong> ${description.substring(0, 40)} <button onclick="EC.Exam.removeDiagnosis('${id}', this.closest('.ec-badge'))" style="background:none;border:none;padding:0 0 0 4px;cursor:pointer;color:inherit">&times;</button>`;
  list.appendChild(row);
}

function addCPTToUI(code, description, fee) {
  const list = document.getElementById('procedure-list');
  if (!list) return;
  const row = document.createElement('div');
  row.className = 'ec-badge ec-badge-accent me-1 mb-1';
  row.innerHTML = `<strong>${code}</strong> ${description.substring(0, 35)} <span style="opacity:.7">$${fee.toFixed(2)}</span>`;
  list.appendChild(row);
  document.getElementById('cpt-search').value = '';
  document.getElementById('cpt-results').style.display = 'none';
}

// ─── Image Viewer / Annotation ─────────────────────────────────────────────
EC.ImageViewer = {
  canvas: null,
  ctx: null,
  isDrawing: false,
  tool: 'arrow',
  color: '#F68026',
  annotations: [],

  init(canvasId) {
    this.canvas = document.getElementById(canvasId);
    if (!this.canvas) return;
    this.ctx = this.canvas.getContext('2d');
    this.canvas.addEventListener('mousedown', e => this.startDraw(e));
    this.canvas.addEventListener('mousemove', e => this.draw(e));
    this.canvas.addEventListener('mouseup', e => this.endDraw(e));
    this.canvas.addEventListener('touchstart', e => this.startDraw(e.touches[0]));
    this.canvas.addEventListener('touchmove', e => { e.preventDefault(); this.draw(e.touches[0]); }, { passive: false });
    this.canvas.addEventListener('touchend', e => this.endDraw(e.changedTouches[0]));
  },

  setTool(tool) { this.tool = tool; },
  setColor(color) { this.color = color; },

  startDraw(e) {
    this.isDrawing = true;
    const r = this.canvas.getBoundingClientRect();
    this.startX = (e.clientX - r.left) * (this.canvas.width / r.width);
    this.startY = (e.clientY - r.top) * (this.canvas.height / r.height);
  },

  draw(e) {
    if (!this.isDrawing) return;
    const r = this.canvas.getBoundingClientRect();
    const x = (e.clientX - r.left) * (this.canvas.width / r.width);
    const y = (e.clientY - r.top) * (this.canvas.height / r.height);
    this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height);
    this.redrawAnnotations();
    this.ctx.strokeStyle = this.color;
    this.ctx.lineWidth = 2;
    if (this.tool === 'circle') {
      const r2 = Math.sqrt(Math.pow(x - this.startX, 2) + Math.pow(y - this.startY, 2));
      this.ctx.beginPath();
      this.ctx.arc(this.startX, this.startY, r2, 0, 2 * Math.PI);
      this.ctx.stroke();
    } else if (this.tool === 'arrow') {
      drawArrow(this.ctx, this.startX, this.startY, x, y, this.color);
    } else if (this.tool === 'rect') {
      this.ctx.strokeRect(this.startX, this.startY, x - this.startX, y - this.startY);
    }
  },

  endDraw(e) {
    if (!this.isDrawing) return;
    this.isDrawing = false;
    const r = this.canvas.getBoundingClientRect();
    const x = (e.clientX - r.left) * (this.canvas.width / r.width);
    const y = (e.clientY - r.top) * (this.canvas.height / r.height);
    this.annotations.push({ tool: this.tool, color: this.color, sx: this.startX, sy: this.startY, ex: x, ey: y });
  },

  redrawAnnotations() {
    this.annotations.forEach(a => {
      this.ctx.strokeStyle = a.color;
      this.ctx.lineWidth = 2;
      if (a.tool === 'arrow') drawArrow(this.ctx, a.sx, a.sy, a.ex, a.ey, a.color);
      else if (a.tool === 'circle') {
        const r = Math.sqrt(Math.pow(a.ex - a.sx, 2) + Math.pow(a.ey - a.sy, 2));
        this.ctx.beginPath(); this.ctx.arc(a.sx, a.sy, r, 0, 2 * Math.PI); this.ctx.stroke();
      } else if (a.tool === 'rect') this.ctx.strokeRect(a.sx, a.sy, a.ex - a.sx, a.ey - a.sy);
    });
  },

  clearAll() { this.annotations = []; this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height); }
};

function drawArrow(ctx, x1, y1, x2, y2, color) {
  const headlen = 14;
  const angle = Math.atan2(y2 - y1, x2 - x1);
  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.stroke();
  ctx.beginPath();
  ctx.moveTo(x2, y2);
  ctx.lineTo(x2 - headlen * Math.cos(angle - Math.PI / 6), y2 - headlen * Math.sin(angle - Math.PI / 6));
  ctx.moveTo(x2, y2);
  ctx.lineTo(x2 - headlen * Math.cos(angle + Math.PI / 6), y2 - headlen * Math.sin(angle + Math.PI / 6));
  ctx.stroke();
}

// ─── Utility ───────────────────────────────────────────────────────────────
EC.Utils = {
  formatDate: d => new Date(d).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }),
  formatTime: d => new Date(d).toLocaleTimeString('en-US', { hour: '2-digit', minute: '2-digit' }),
  debounce: (fn, ms) => { let t; return (...args) => { clearTimeout(t); t = setTimeout(() => fn(...args), ms); }; },
  formatCurrency: n => '$' + Number(n).toLocaleString('en-US', { minimumFractionDigits: 2 })
};
