using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;

namespace EyeCareEHR.Infrastructure.Services
{
    // ── Interfaces ────────────────────────────────────────────────────────────
    public interface IPatientService
    {
        Task<Patient?> GetByIdAsync(Guid id);
        Task<Patient?> GetByMRNAsync(string mrn);
        Task<List<Patient>> SearchAsync(string query, int page = 1, int size = 20);
        Task<Patient> CreateAsync(Patient patient);
        Task<Patient> UpdateAsync(Patient patient);
        Task<bool>    SoftDeleteAsync(Guid id);
        Task<string>  GenerateMRNAsync(Guid practiceId);
    }

    public interface IAppointmentService
    {
        Task<Appointment?> GetByIdAsync(Guid id);
        Task<List<Appointment>> GetByProviderDateAsync(string providerId, DateTime date);
        Task<List<Appointment>> GetByLocationRangeAsync(Guid locationId, DateTime start, DateTime end);
        Task<Appointment> CreateAsync(Appointment appt);
        Task<Appointment> UpdateStatusAsync(Guid id, string status);
        Task<bool> HasConflictAsync(string providerId, DateTime start, DateTime end, Guid? excludeId = null);
    }

    public interface IClinicalNoteService
    {
        Task<ClinicalNote?> GetByIdAsync(Guid id);
        Task<List<ClinicalNote>> GetByPatientAsync(Guid patientId, int page = 1);
        Task<ClinicalNote> CreateAsync(ClinicalNote note);
        Task<ClinicalNote> UpdateAsync(ClinicalNote note);
        Task<ClinicalNote> SignAsync(Guid id, string signedBy);
        Task<string> GenerateAINoteAsync(Guid id);
    }

    public interface IBillingService
    {
        Task<Claim?> GetClaimAsync(Guid id);
        Task<Claim>  CreateClaimAsync(Guid encounterId);
        Task<bool>   SubmitClaimAsync(Guid claimId);
        Task         PostPaymentAsync(Payment payment);
        Task<decimal> GetPatientBalanceAsync(Guid patientId);
    }

    public interface IImagingService
    {
        Task<RetinalImage?> GetImageAsync(Guid id);
        Task<List<RetinalImage>> GetPatientImagesAsync(Guid patientId, string? imageType = null);
        Task<RetinalImage> SaveImageAsync(RetinalImage image);
        Task<bool> TriggerAIAnalysisAsync(Guid imageId);
    }

    public interface IStorageService
    {
        Task<string> UploadAsync(Stream stream, string path, string contentType = "application/octet-stream");
        Task<Stream> DownloadAsync(string path);
        Task DeleteAsync(string path);
    }

    public interface IAuditService
    {
        Task LogAsync(string userId, string action, string entityType, string entityId,
                      bool isPhi = false, string? module = null, Guid? practiceId = null);
    }

    public interface INotificationService
    {
        Task SendAppointmentConfirmationAsync(Guid appointmentId);
        Task SendAppointmentReminderAsync(Guid appointmentId);
        Task SendAlertAsync(string userId, string message);
    }

    public interface ICacheService
    {
        Task<T?> GetAsync<T>(string key);
        Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);
        Task RemoveAsync(string key);
    }

    public interface IInsuranceEligibilityService
    {
        Task<bool> VerifyEligibilityAsync(Guid patientInsuranceId);
    }

    public interface IAIService
    {
        Task<string> GenerateClinicalNoteAsync(string noteType, string? cc, string? hpi, string? vaOd, string? vaOs, string? iopOd, string? iopOs, string? slitLamp, string? fundus);
        Task<string> TranscribeVoiceAsync(Stream audio, string mimeType);
        Task<List<(string Code, string Description, decimal Confidence)>> SuggestICDAsync(string clinicalText);
        Task<List<(string Code, string Description, decimal Fee)>> SuggestCPTAsync(string procedures);
        Task<bool>   DetectPriorAuthAsync(string diagCode, string cptCode, string insurerId);
    }

    // ── Implementations ───────────────────────────────────────────────────────
    public class PatientService : IPatientService
    {
        private readonly EyeCareDbContext _db;
        public PatientService(EyeCareDbContext db) => _db = db;

        public Task<Patient?> GetByIdAsync(Guid id) => _db.Patients
            .Include(p => p.Insurances).ThenInclude(i => i.InsurancePlan)
            .Include(p => p.Allergies)
            .Include(p => p.Medications.Where(m => m.Status == "Active"))
            .Include(p => p.ProblemList.Where(d => d.Status == "Active"))
            .FirstOrDefaultAsync(p => p.Id == id);

        public Task<Patient?> GetByMRNAsync(string mrn) =>
            _db.Patients.FirstOrDefaultAsync(p => p.MRN == mrn);

        public async Task<List<Patient>> SearchAsync(string query, int page = 1, int size = 20)
        {
            var q = _db.Patients.Where(p => !p.IsDeleted);
            if (!string.IsNullOrWhiteSpace(query))
            {
                var lq = query.ToLower();
                q = q.Where(p => p.LastName.ToLower().Contains(lq) ||
                                  p.FirstName.ToLower().Contains(lq) ||
                                  p.MRN.ToLower().Contains(lq) ||
                                  (p.Phone != null && p.Phone.Contains(lq)));
            }
            return await q.OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
                          .Skip((page - 1) * size).Take(size).ToListAsync();
        }

        public async Task<Patient> CreateAsync(Patient p)
        {
            _db.Patients.Add(p);
            await _db.SaveChangesAsync();
            return p;
        }

        public async Task<Patient> UpdateAsync(Patient p)
        {
            _db.Patients.Update(p);
            await _db.SaveChangesAsync();
            return p;
        }

        public async Task<bool> SoftDeleteAsync(Guid id)
        {
            var p = await _db.Patients.FindAsync(id);
            if (p == null) return false;
            p.IsActive = false;
            p.IsDeleted = true;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<string> GenerateMRNAsync(Guid practiceId)
        {
            var count = await _db.Patients.CountAsync(p => p.PracticeId == practiceId);
            return $"VC-{(count + 1):D6}";
        }
    }

    public class AppointmentService : IAppointmentService
    {
        private readonly EyeCareDbContext _db;
        private readonly INotificationService _notify;
        public AppointmentService(EyeCareDbContext db, INotificationService notify)
        { _db = db; _notify = notify; }

        public Task<Appointment?> GetByIdAsync(Guid id) => _db.Appointments
            .Include(a => a.Patient).Include(a => a.Provider).Include(a => a.Location)
            .FirstOrDefaultAsync(a => a.Id == id);

        public Task<List<Appointment>> GetByProviderDateAsync(string providerId, DateTime date) =>
            _db.Appointments.Include(a => a.Patient)
               .Where(a => a.ProviderId == providerId && a.ScheduledStart.Date == date.Date && a.Status != "Cancelled")
               .OrderBy(a => a.ScheduledStart).ToListAsync();

        public Task<List<Appointment>> GetByLocationRangeAsync(Guid locationId, DateTime start, DateTime end) =>
            _db.Appointments.Include(a => a.Patient).Include(a => a.Provider)
               .Where(a => a.LocationId == locationId && a.ScheduledStart >= start && a.ScheduledStart <= end)
               .OrderBy(a => a.ScheduledStart).ToListAsync();

        public async Task<Appointment> CreateAsync(Appointment a)
        {
            a.ConfirmationCode = Guid.NewGuid().ToString("N")[..8].ToUpper();
            _db.Appointments.Add(a);
            await _db.SaveChangesAsync();
            await _notify.SendAppointmentConfirmationAsync(a.Id);
            return a;
        }

        public async Task<Appointment> UpdateStatusAsync(Guid id, string status)
        {
            var a = await _db.Appointments.FindAsync(id) ?? throw new KeyNotFoundException();
            a.Status = status;
            if (status == "Arrived")   a.ActualStart = DateTime.UtcNow;
            if (status == "Completed") a.ActualEnd   = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return a;
        }

        public Task<bool> HasConflictAsync(string providerId, DateTime start, DateTime end, Guid? excludeId = null) =>
            _db.Appointments.AnyAsync(a =>
                a.ProviderId == providerId && a.Status != "Cancelled" &&
                (excludeId == null || a.Id != excludeId) &&
                a.ScheduledStart < end && a.ScheduledEnd > start);
    }

    public class ClinicalNoteService : IClinicalNoteService
    {
        private readonly EyeCareDbContext _db;
        private readonly IAIService _ai;
        public ClinicalNoteService(EyeCareDbContext db, IAIService ai) { _db = db; _ai = ai; }

        public Task<ClinicalNote?> GetByIdAsync(Guid id) => _db.ClinicalNotes
            .Include(n => n.Patient).Include(n => n.Provider)
            .Include(n => n.Diagnoses).Include(n => n.Procedures)
            .Include(n => n.PediatricsExam).Include(n => n.RetinaExam)
            .FirstOrDefaultAsync(n => n.Id == id);

        public Task<List<ClinicalNote>> GetByPatientAsync(Guid patientId, int page = 1) =>
            _db.ClinicalNotes.Include(n => n.Provider)
               .Where(n => n.PatientId == patientId)
               .OrderByDescending(n => n.EncounterDate)
               .Skip((page - 1) * 10).Take(10).ToListAsync();

        public async Task<ClinicalNote> CreateAsync(ClinicalNote n)
        {
            n.Status = "Draft";
            _db.ClinicalNotes.Add(n);
            await _db.SaveChangesAsync();
            return n;
        }

        public async Task<ClinicalNote> UpdateAsync(ClinicalNote n)
        {
            _db.ClinicalNotes.Update(n);
            await _db.SaveChangesAsync();
            return n;
        }

        public async Task<ClinicalNote> SignAsync(Guid id, string signedBy)
        {
            var n = await _db.ClinicalNotes.FindAsync(id) ?? throw new KeyNotFoundException();
            n.Status   = "Signed";
            n.SignedAt = DateTime.UtcNow;
            n.SignedBy = signedBy;
            await _db.SaveChangesAsync();
            return n;
        }

        public async Task<string> GenerateAINoteAsync(Guid id)
        {
            var n = await GetByIdAsync(id) ?? throw new KeyNotFoundException();
            var text = await _ai.GenerateClinicalNoteAsync(
                n.NoteType, n.ChiefComplaint, n.HistoryOfPresentIllness,
                n.VADistanceOD, n.VADistanceOS,
                n.IOPRightEye?.ToString(), n.IOPLeftEye?.ToString(),
                n.LensOD, n.FundusOD);
            n.AIGeneratedNote = text;
            await _db.SaveChangesAsync();
            return text;
        }
    }

    public class BillingService : IBillingService
    {
        private readonly EyeCareDbContext _db;
        public BillingService(EyeCareDbContext db) => _db = db;

        public Task<Claim?> GetClaimAsync(Guid id) =>
            _db.Claims.Include(c => c.ClaimLines).Include(c => c.Payments).FirstOrDefaultAsync(c => c.Id == id);

        public async Task<Claim> CreateClaimAsync(Guid encounterId)
        {
            var enc = await _db.Encounters.FindAsync(encounterId) ?? throw new KeyNotFoundException();
            var claim = new Claim { EncounterId = encounterId, PatientId = enc.PatientId,
                InsurancePlanId = Guid.Empty, ServiceDate = enc.EncounterDate, Status = "Draft" };
            _db.Claims.Add(claim);
            await _db.SaveChangesAsync();
            return claim;
        }

        public async Task<bool> SubmitClaimAsync(Guid claimId)
        {
            var c = await _db.Claims.FindAsync(claimId);
            if (c == null) return false;
            c.Status = "Submitted";
            c.SubmittedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task PostPaymentAsync(Payment payment)
        {
            _db.Payments.Add(payment);
            var claim = await _db.Claims.FindAsync(payment.ClaimId);
            if (claim != null)
            {
                if (payment.PaymentType == "Insurance") claim.InsurancePayment += payment.Amount;
                else claim.PatientResponsibility = Math.Max(0, claim.PatientResponsibility - payment.Amount);
                claim.Balance = claim.TotalCharges - claim.InsurancePayment - claim.AdjustmentAmount - (claim.TotalCharges - claim.PatientResponsibility - claim.InsurancePayment - claim.AdjustmentAmount);
                if (claim.Balance <= 0) { claim.Balance = 0; claim.Status = "Paid"; claim.PaidAt = DateTime.UtcNow; }
            }
            await _db.SaveChangesAsync();
        }

        public Task<decimal> GetPatientBalanceAsync(Guid patientId) =>
            _db.Claims.Where(c => c.PatientId == patientId).SumAsync(c => c.Balance);
    }

    public class ImagingService : IImagingService
    {
        private readonly EyeCareDbContext _db;
        private readonly IAIService _ai;
        public ImagingService(EyeCareDbContext db, IAIService ai) { _db = db; _ai = ai; }

        public Task<RetinalImage?> GetImageAsync(Guid id) => _db.RetinalImages.FindAsync(id).AsTask();

        public Task<List<RetinalImage>> GetPatientImagesAsync(Guid patientId, string? imageType = null)
        {
            var q = _db.RetinalImages.Where(i => i.PatientId == patientId && i.Status == "Active");
            if (!string.IsNullOrEmpty(imageType)) q = q.Where(i => i.ImageType == imageType);
            return q.OrderByDescending(i => i.CapturedAt).ToListAsync();
        }

        public async Task<RetinalImage> SaveImageAsync(RetinalImage image)
        {
            _db.RetinalImages.Add(image);
            await _db.SaveChangesAsync();
            return image;
        }

        public async Task<bool> TriggerAIAnalysisAsync(Guid imageId)
        {
            var img = await _db.RetinalImages.FindAsync(imageId);
            if (img == null) return false;
            img.AIAnalysisPerformed = true;
            img.AIAnalyzedAt = DateTime.UtcNow;
            img.AIFindings = "AI analysis queued — results pending.";
            await _db.SaveChangesAsync();
            return true;
        }
    }

    // Stubs
    public class AzureBlobStorageService : IStorageService
    {
        public Task<string> UploadAsync(Stream s, string path, string ct = "application/octet-stream") => Task.FromResult(path);
        public Task<Stream> DownloadAsync(string path) => Task.FromResult<Stream>(Stream.Null);
        public Task DeleteAsync(string path) => Task.CompletedTask;
    }

    public class AuditService : IAuditService
    {
        private readonly EyeCareDbContext _db;
        public AuditService(EyeCareDbContext db) => _db = db;
        public async Task LogAsync(string userId, string action, string entityType, string entityId,
            bool isPhi = false, string? module = null, Guid? practiceId = null)
        {
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = userId, Action = action, EntityType = entityType, EntityId = entityId,
                IsPhiAccess = isPhi, Module = module, PracticeId = practiceId, Timestamp = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }
    }

    public class NotificationService : INotificationService
    {
        private readonly ILogger<NotificationService> _logger;
        public NotificationService(ILogger<NotificationService> logger) => _logger = logger;
        public Task SendAppointmentConfirmationAsync(Guid id) { _logger.LogInformation("Confirmation sent for appt {Id}", id); return Task.CompletedTask; }
        public Task SendAppointmentReminderAsync(Guid id)     { _logger.LogInformation("Reminder sent for appt {Id}", id); return Task.CompletedTask; }
        public Task SendAlertAsync(string userId, string msg) { _logger.LogInformation("Alert to {UserId}: {Msg}", userId, msg); return Task.CompletedTask; }
    }

    public class RedisCacheService : ICacheService
    {
        private readonly Microsoft.Extensions.Caching.Distributed.IDistributedCache _cache;
        public RedisCacheService(Microsoft.Extensions.Caching.Distributed.IDistributedCache cache) => _cache = cache;
        public async Task<T?> GetAsync<T>(string key) {
            var v = await _cache.GetStringAsync(key);
            return v == null ? default : JsonSerializer.Deserialize<T>(v);
        }
        public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null) =>
            _cache.SetStringAsync(key, JsonSerializer.Serialize(value),
                new Microsoft.Extensions.Caching.Distributed.DistributedCacheEntryOptions
                { AbsoluteExpirationRelativeToNow = expiry ?? TimeSpan.FromMinutes(30) });
        public Task RemoveAsync(string key) => _cache.RemoveAsync(key);
    }

    public class InsuranceEligibilityService : IInsuranceEligibilityService
    {
        private readonly EyeCareDbContext _db;
        public InsuranceEligibilityService(EyeCareDbContext db) => _db = db;
        public async Task<bool> VerifyEligibilityAsync(Guid patientInsuranceId)
        {
            var ins = await _db.PatientInsurances.FindAsync(patientInsuranceId);
            if (ins == null) return false;
            ins.IsVerified = true;
            ins.LastVerifiedDate = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }
    }

    public class AIService : IAIService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<AIService> _logger;
        public AIService(IConfiguration config, ILogger<AIService> logger)
        { _config = config; _logger = logger; }

        public async Task<string> GenerateClinicalNoteAsync(string noteType, string? cc, string? hpi,
            string? vaOd, string? vaOs, string? iopOd, string? iopOs, string? slitLamp, string? fundus)
        {
            var prompt = $"You are an ophthalmology clinical documentation assistant. Generate a professional SOAP note:\n" +
                         $"Visit Type: {noteType}\nChief Complaint: {cc}\nHPI: {hpi}\n" +
                         $"VA OD: {vaOd} | VA OS: {vaOs}\nIOP OD: {iopOd} mmHg | OS: {iopOs} mmHg\n" +
                         $"Slit Lamp: {slitLamp}\nFundus: {fundus}\n\nGenerate a complete, professional clinical note.";
            return await CallAnthropicAsync(prompt, 1500);
        }

        public async Task<string> TranscribeVoiceAsync(Stream audio, string mimeType)
        {
            var key = _config["AI:OpenAI:ApiKey"];
            if (string.IsNullOrEmpty(key)) return "[Voice transcription not configured]";
            try
            {
                using var client = new System.Net.Http.HttpClient();
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
                using var content = new MultipartFormDataContent();
                content.Add(new StreamContent(audio), "file", "audio.webm");
                content.Add(new StringContent("whisper-1"), "model");
                var resp = await client.PostAsync("https://api.openai.com/v1/audio/transcriptions", content);
                if (!resp.IsSuccessStatusCode) return "[Transcription failed]";
                var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                return json.RootElement.GetProperty("text").GetString() ?? "";
            }
            catch (Exception ex) { _logger.LogError(ex, "Voice transcription failed"); return "[Error]"; }
        }

        public async Task<List<(string Code, string Description, decimal Confidence)>> SuggestICDAsync(string text)
        {
            var prompt = $"Suggest ICD-10-CM codes for ophthalmology: {text}\nReturn JSON only: {{\"codes\":[{{\"code\":\"H25.11\",\"description\":\"...\",\"confidence\":0.9}}]}}";
            var result = await CallAnthropicAsync(prompt, 500);
            try
            {
                var doc = JsonDocument.Parse(ExtractJson(result));
                return doc.RootElement.GetProperty("codes").EnumerateArray()
                    .Select(c => (c.GetProperty("code").GetString() ?? "", c.GetProperty("description").GetString() ?? "", c.TryGetProperty("confidence", out var cf) ? cf.GetDecimal() : 0.8m))
                    .ToList();
            }
            catch { return new(); }
        }

        public async Task<List<(string Code, string Description, decimal Fee)>> SuggestCPTAsync(string procedures)
        {
            var prompt = $"Suggest CPT codes for ophthalmology procedures: {procedures}\nReturn JSON only: {{\"codes\":[{{\"code\":\"92004\",\"description\":\"...\",\"fee\":185.00}}]}}";
            var result = await CallAnthropicAsync(prompt, 500);
            try
            {
                var doc = JsonDocument.Parse(ExtractJson(result));
                return doc.RootElement.GetProperty("codes").EnumerateArray()
                    .Select(c => (c.GetProperty("code").GetString() ?? "", c.GetProperty("description").GetString() ?? "", c.TryGetProperty("fee", out var f) ? f.GetDecimal() : 0m))
                    .ToList();
            }
            catch { return new(); }
        }

        public async Task<bool> DetectPriorAuthAsync(string diagCode, string cptCode, string insurerId)
        {
            var prompt = $"Does CPT {cptCode} with ICD-10 {diagCode} typically require prior auth for payer {insurerId}? Return JSON: {{\"requires_auth\":true}}";
            var result = await CallAnthropicAsync(prompt, 100);
            try { return JsonDocument.Parse(ExtractJson(result)).RootElement.GetProperty("requires_auth").GetBoolean(); }
            catch { return false; }
        }

        private async Task<string> CallAnthropicAsync(string prompt, int maxTokens)
        {
            var key   = _config["AI:Anthropic:ApiKey"];
            var model = _config["AI:Anthropic:Model"] ?? "claude-sonnet-4-20250514";
            if (string.IsNullOrEmpty(key)) return "[AI not configured — add Anthropic API key to appsettings]";
            try
            {
                using var client = new System.Net.Http.HttpClient();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("x-api-key", key);
                client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
                var body = JsonSerializer.Serialize(new { model, max_tokens = maxTokens, messages = new[] { new { role = "user", content = prompt } } });
                var resp = await client.PostAsync("https://api.anthropic.com/v1/messages", new StringContent(body, Encoding.UTF8, "application/json"));
                if (!resp.IsSuccessStatusCode) return "[AI call failed]";
                var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                return doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? "";
            }
            catch (Exception ex) { _logger.LogError(ex, "Anthropic call failed"); return "[AI error]"; }
        }

        private static string ExtractJson(string text)
        {
            var s = text.IndexOf('{'); var e = text.LastIndexOf('}');
            return (s >= 0 && e >= s) ? text[s..(e + 1)] : "{}";
        }
    }
}
