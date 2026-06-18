using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

// ═══════════════════════════════════════════════════════════════════════════
//  EyeCare EHR — All Domain Entities (single file, single namespace)
//  Namespace: EyeCareEHR.Core.Entities
// ═══════════════════════════════════════════════════════════════════════════
namespace EyeCareEHR.Core.Entities
{
    // ── Base ──────────────────────────────────────────────────────────────────
    public abstract class BaseEntity
    {
        [Key] public Guid Id { get; set; } = Guid.NewGuid();
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; } = false;
    }

    // ── Identity / Users ──────────────────────────────────────────────────────
    public class ApplicationUser : IdentityUser
    {
        [MaxLength(100)] public string FirstName { get; set; } = string.Empty;
        [MaxLength(100)] public string LastName  { get; set; } = string.Empty;
        [MaxLength(50)]  public string? Title { get; set; }
        [MaxLength(100)] public string? Credentials { get; set; }
        [MaxLength(100)] public string? Specialty { get; set; }
        [MaxLength(20)]  public string? NPI { get; set; }
        [MaxLength(50)]  public string? DEANumber { get; set; }
        [MaxLength(50)]  public string? StateLicense { get; set; }
        public Guid?   PracticeId { get; set; }
        public Guid?   LocationId { get; set; }
        public Guid?   PatientId  { get; set; }   // set when Role == "PatientPortal" — links login to their chart
        [MaxLength(50)] public string  Role { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public bool MFAEnabled { get; set; } = false;
        public DateTime? LastLoginAt { get; set; }
        public int FailedLoginAttempts { get; set; } = 0;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        [MaxLength(10)] public string? Theme { get; set; } = "light";

        [NotMapped] public string FullName =>
            $"{(string.IsNullOrEmpty(Title) ? "" : Title + " ")}{FirstName} {LastName}".Trim();

        public virtual Practice? Practice { get; set; }
        public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    }

    // ── Practice ──────────────────────────────────────────────────────────────
    public class Practice : BaseEntity
    {
        [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
        [MaxLength(200)] public string? LegalName { get; set; }
        [MaxLength(50)]  public string? TaxId { get; set; }
        [MaxLength(50)]  public string? NPI { get; set; }
        [MaxLength(20)]  public string? Phone { get; set; }
        [MaxLength(20)]  public string? Fax { get; set; }
        [MaxLength(200)] public string? Email { get; set; }
        [MaxLength(200)] public string? Website { get; set; }
        [MaxLength(500)] public string? LogoPath { get; set; }
        [MaxLength(50)]  public string? PracticeType { get; set; }
        [MaxLength(100)] public string? Specialty { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsMultiLocation { get; set; } = false;
        [MaxLength(50)]  public string? SubscriptionPlan { get; set; } = "Enterprise";
        public DateTime? SubscriptionExpiry { get; set; }
        public int MaxUsers { get; set; } = 50;
        // Branding JSON: {"primaryColor":"#004B8E","accentColor":"#F68026"}
        public string? BrandingJson { get; set; }
        // Settings JSON
        public string? SettingsJson { get; set; }

        public virtual ICollection<PracticeLocation> Locations   { get; set; } = new List<PracticeLocation>();
        public virtual ICollection<ApplicationUser>  Staff       { get; set; } = new List<ApplicationUser>();
        public virtual ICollection<Patient>          Patients    { get; set; } = new List<Patient>();
        public virtual ICollection<InsurancePlan>    InsurancePlans { get; set; } = new List<InsurancePlan>();
        public virtual ICollection<ExamTemplate>     ExamTemplates  { get; set; } = new List<ExamTemplate>();
    }

    public class PracticeLocation : BaseEntity
    {
        public Guid PracticeId { get; set; }
        [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
        [MaxLength(200)] public string? Address1 { get; set; }
        [MaxLength(200)] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(50)]  public string? State { get; set; }
        [MaxLength(20)]  public string? ZipCode { get; set; }
        [MaxLength(20)]  public string? Phone { get; set; }
        [MaxLength(20)]  public string? Fax { get; set; }
        [MaxLength(50)]  public string? NPI { get; set; }
        [MaxLength(100)] public string? PlaceOfService { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsMainLocation { get; set; } = false;
        // JSON: {"Mon":"08:00-17:00", ...}
        public string? OperatingHoursJson { get; set; }

        public virtual Practice? Practice { get; set; }
        public virtual ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    }

    public class ExamTemplate : BaseEntity
    {
        public Guid? PracticeId { get; set; }
        [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string TemplateType { get; set; } = string.Empty;
        [MaxLength(500)] public string? Description { get; set; }
        public string TemplateJson { get; set; } = "{}";
        public bool IsDefault { get; set; } = false;
        public bool IsActive  { get; set; } = true;
        public int  SortOrder { get; set; } = 0;
    }

    // ── Patient ───────────────────────────────────────────────────────────────
    public class Patient : BaseEntity
    {
        [Required, MaxLength(50)]  public string MRN       { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string FirstName { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string LastName  { get; set; } = string.Empty;
        [MaxLength(100)] public string? MiddleName { get; set; }
        [Required] public DateTime DateOfBirth { get; set; }
        [Required, MaxLength(10)] public string Gender { get; set; } = string.Empty;
        [MaxLength(20)]  public string? Race { get; set; }
        [MaxLength(30)]  public string? Ethnicity { get; set; }
        [MaxLength(50)]  public string? PreferredLanguage { get; set; }
        [MaxLength(20)]  public string? MaritalStatus { get; set; }

        // Contact
        [MaxLength(200)] public string? Address1 { get; set; }
        [MaxLength(200)] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(50)]  public string? State { get; set; }
        [MaxLength(20)]  public string? ZipCode { get; set; }
        [MaxLength(20)]  public string? Phone { get; set; }
        [MaxLength(20)]  public string? MobilePhone { get; set; }
        [MaxLength(200)] public string? Email { get; set; }

        // Identifiers (SSN stored encrypted)
        [MaxLength(200)] public string? SSNEncrypted { get; set; }
        [MaxLength(50)]  public string? DriversLicense { get; set; }

        // Practice linkage
        public Guid PracticeId { get; set; }
        public string? PrimaryProviderId { get; set; }

        // Ophthalmic flags
        public bool IsGlaucomaPatient            { get; set; } = false;
        public bool IsDiabeticPatient            { get; set; } = false;
        public bool IsMacularDegenerationPatient { get; set; } = false;
        public bool IsPediatricPatient           { get; set; } = false;
        public bool IsRetinaPatient              { get; set; } = false;

        // Status
        public bool IsActive   { get; set; } = true;
        public bool IsDeceased { get; set; } = false;
        public DateTime? DeceasedDate { get; set; }
        public bool HasPortalAccess { get; set; } = false;

        // Consent
        public bool      HipaaConsentSigned     { get; set; } = false;
        public DateTime? HipaaConsentDate        { get; set; }
        public bool      TextMessageConsent      { get; set; } = false;
        public bool      EmailReminderConsent    { get; set; } = false;
        public bool      FinancialPolicyAccepted { get; set; } = false;

        [NotMapped] public int    Age      => DateTime.Today.Year - DateOfBirth.Year - (DateTime.Today.DayOfYear < DateOfBirth.DayOfYear ? 1 : 0);
        [NotMapped] public string FullName => $"{FirstName} {LastName}".Trim();

        public virtual Practice?              Practice        { get; set; }
        public virtual EmergencyContact?      EmergencyContact { get; set; }
        public virtual ICollection<PatientInsurance>  Insurances   { get; set; } = new List<PatientInsurance>();
        public virtual ICollection<PatientAllergy>    Allergies    { get; set; } = new List<PatientAllergy>();
        public virtual ICollection<PatientMedication> Medications  { get; set; } = new List<PatientMedication>();
        public virtual ICollection<PatientDiagnosis>  ProblemList  { get; set; } = new List<PatientDiagnosis>();
        public virtual ICollection<FamilyHistory>     FamilyHistories  { get; set; } = new List<FamilyHistory>();
        public virtual ICollection<SurgicalHistory>   SurgicalHistories{ get; set; } = new List<SurgicalHistory>();
        public virtual ICollection<PatientVital>      Vitals       { get; set; } = new List<PatientVital>();
        public virtual ICollection<ConsentForm>       ConsentForms { get; set; } = new List<ConsentForm>();
        public virtual ICollection<PatientDocument>   Documents    { get; set; } = new List<PatientDocument>();
        public virtual ICollection<Appointment>       Appointments { get; set; } = new List<Appointment>();
        public virtual ICollection<ClinicalNote>      ClinicalNotes{ get; set; } = new List<ClinicalNote>();
        public virtual ICollection<RetinalImage>      RetinalImages{ get; set; } = new List<RetinalImage>();
    }

    public class EmergencyContact : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(200)] public string Name         { get; set; } = string.Empty;
        [Required, MaxLength(50)]  public string Relationship { get; set; } = string.Empty;
        [MaxLength(20)]  public string? Phone { get; set; }
        [MaxLength(200)] public string? Email { get; set; }
        public bool IsLegalGuardian { get; set; } = false;
        public virtual Patient? Patient { get; set; }
    }

    public class InsurancePlan : BaseEntity
    {
        public Guid? PracticeId { get; set; }
        [Required, MaxLength(200)] public string PayerName { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string PlanName  { get; set; } = string.Empty;
        [MaxLength(50)]  public string? PayerId           { get; set; }
        [MaxLength(50)]  public string? ElectronicPayerId { get; set; }
        [MaxLength(50)]  public string? InsuranceType     { get; set; }
        [MaxLength(20)]  public string? Phone             { get; set; }
        [MaxLength(200)] public string? AuthorizationPhone { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? DefaultCopay { get; set; }
        public bool RequiresPriorAuth       { get; set; } = false;
        public bool AcceptsElectronicClaims { get; set; } = true;
        public bool IsActive { get; set; } = true;
    }

    public class PatientInsurance : BaseEntity
    {
        public Guid PatientId      { get; set; }
        public Guid InsurancePlanId{ get; set; }
        [Required, MaxLength(50)]  public string InsuranceType { get; set; } = "Primary";
        [Required, MaxLength(100)] public string MemberId      { get; set; } = string.Empty;
        [MaxLength(100)] public string? GroupNumber            { get; set; }
        [Required, MaxLength(200)] public string SubscriberName{ get; set; } = string.Empty;
        public DateTime SubscriberDOB { get; set; }
        [MaxLength(50)] public string? RelationshipToSubscriber { get; set; }
        public DateTime  EffectiveDate   { get; set; }
        public DateTime? TerminationDate { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? Copay       { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? Deductible  { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? DeductibleMet { get; set; }
        public bool      IsVerified      { get; set; } = false;
        public DateTime? LastVerifiedDate{ get; set; }
        public bool IsActive { get; set; } = true;
        public virtual Patient?       Patient       { get; set; }
        public virtual InsurancePlan? InsurancePlan { get; set; }
    }

    public class PatientAllergy : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(200)] public string Allergen { get; set; } = string.Empty;
        [MaxLength(50)]  public string? AllergenType { get; set; }
        [MaxLength(500)] public string? Reaction     { get; set; }
        [MaxLength(50)]  public string? Severity     { get; set; }
        [MaxLength(50)]  public string? Status       { get; set; } = "Active";
        public virtual Patient? Patient { get; set; }
    }

    public class PatientMedication : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(200)] public string MedicationName { get; set; } = string.Empty;
        [MaxLength(100)] public string? Dosage    { get; set; }
        [MaxLength(50)]  public string? Frequency { get; set; }
        [MaxLength(50)]  public string? Route     { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate   { get; set; }
        [MaxLength(50)]  public string? Status { get; set; } = "Active";
        public bool IsOphthalmicDrop { get; set; } = false;
        [MaxLength(20)]  public string? Eye { get; set; }
        [MaxLength(500)] public string? Instructions { get; set; }
        public virtual Patient? Patient { get; set; }
    }

    public class PatientDiagnosis : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(20)]  public string ICD10Code   { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string Description { get; set; } = string.Empty;
        [MaxLength(50)]  public string? Status { get; set; } = "Active";
        public DateTime? OnsetDate    { get; set; }
        public DateTime? ResolvedDate { get; set; }
        public bool IsChronicCondition { get; set; } = false;
        public virtual Patient? Patient { get; set; }
    }

    public class FamilyHistory : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(50)]  public string Relationship { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string Condition    { get; set; } = string.Empty;
        [MaxLength(20)]  public string? ICD10Code { get; set; }
        public bool IsOphthalmicCondition { get; set; } = false;
        public virtual Patient? Patient { get; set; }
    }

    public class SurgicalHistory : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(500)] public string ProcedureName { get; set; } = string.Empty;
        [MaxLength(20)]  public string? CPTCode  { get; set; }
        public DateTime? SurgeryDate { get; set; }
        [MaxLength(200)] public string? Surgeon  { get; set; }
        [MaxLength(200)] public string? Facility { get; set; }
        public bool IsOphthalmicProcedure { get; set; } = false;
        [MaxLength(10)] public string? Eye { get; set; }
        public virtual Patient? Patient { get; set; }
    }

    public class PatientVital : BaseEntity
    {
        public Guid PatientId { get; set; }
        public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
        [Column(TypeName="decimal(5,1)")] public decimal? HeightInches { get; set; }
        [Column(TypeName="decimal(6,1)")] public decimal? WeightLbs    { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? BMI          { get; set; }
        public int? BloodPressureSystolic  { get; set; }
        public int? BloodPressureDiastolic { get; set; }
        public int? HeartRate { get; set; }
        [MaxLength(200)] public string? RecordedBy { get; set; }
        public virtual Patient? Patient { get; set; }
    }

    public class ConsentForm : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(200)] public string FormType { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string FormName { get; set; } = string.Empty;
        public DateTime SignedAt { get; set; }
        [MaxLength(200)] public string? SignedBy { get; set; }
        public bool IsRevoked { get; set; } = false;
        public virtual Patient? Patient { get; set; }
    }

    public class PatientDocument : BaseEntity
    {
        public Guid PatientId { get; set; }
        [Required, MaxLength(200)] public string DocumentName { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string DocumentType { get; set; } = string.Empty;
        [Required] public string StoragePath { get; set; } = string.Empty;
        [MaxLength(50)] public string? MimeType { get; set; }
        public long FileSizeBytes { get; set; } = 0;
        [MaxLength(500)] public string? Description { get; set; }
        [MaxLength(200)] public string? UploadedBy  { get; set; }
        // Review + Signature
        public bool      IsReviewed   { get; set; } = false;
        [MaxLength(200)] public string? ReviewedBy  { get; set; }
        public DateTime? ReviewedAt   { get; set; }
        public bool      IsSigned     { get; set; } = false;
        [MaxLength(200)] public string? SignedBy     { get; set; }
        public DateTime? SignedAt     { get; set; }
        [MaxLength(50)]  public string? SignatureType{ get; set; } // Provider, Patient, Both
        [MaxLength(100)] public string? Category     { get; set; } // Scanned, Lab, Radiology, Consent, Clinical, Other
        public virtual Patient? Patient { get; set; }
    }

    // ── Appointment ───────────────────────────────────────────────────────────
    public class Appointment : BaseEntity
    {
        public Guid   PatientId  { get; set; }
        public Guid   LocationId { get; set; }
        [Required] public string ProviderId { get; set; } = string.Empty;
        [Required] public DateTime ScheduledStart { get; set; }
        [Required] public DateTime ScheduledEnd   { get; set; }
        public DateTime? ActualStart { get; set; }
        public DateTime? ActualEnd   { get; set; }
        [Required, MaxLength(100)] public string AppointmentType { get; set; } = string.Empty;
        [MaxLength(100)] public string? VisitType { get; set; }
        [MaxLength(50)]  public string  Status    { get; set; } = "Scheduled";
        [MaxLength(100)] public string? CancellationReason { get; set; }
        [MaxLength(500)] public string? ChiefComplaint     { get; set; }
        [MaxLength(2000)]public string? Notes              { get; set; }
        public bool IsRetinaInjection { get; set; } = false;
        public bool IsPediatricVisit  { get; set; } = false;
        public bool IsSurgeryConsult  { get; set; } = false;
        public bool ReminderSent      { get; set; } = false;
        public DateTime? ReminderSentAt { get; set; }
        [MaxLength(50)] public string? RoomNumber { get; set; }
        public bool IsTelemedicine { get; set; } = false;
        public int? WaitTimeMinutes { get; set; }
        [MaxLength(50)]  public string? ConfirmationCode { get; set; }
        public bool PatientConfirmed { get; set; } = false;
        public Guid? EncounterId { get; set; }
        [MaxLength(100)] public string? AuthorizationNumber { get; set; }

        public virtual Patient?          Patient   { get; set; }
        public virtual PracticeLocation? Location  { get; set; }
        public virtual ApplicationUser?  Provider  { get; set; }
        public virtual ClinicalNote?     ClinicalNote { get; set; }
    }

    // ── Clinical Notes ────────────────────────────────────────────────────────
    public class ClinicalNote : BaseEntity
    {
        public Guid   PatientId     { get; set; }
        public Guid   AppointmentId { get; set; }
        [Required] public string ProviderId { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string NoteType { get; set; } = string.Empty;
        public DateTime EncounterDate { get; set; }
        [MaxLength(50)] public string Status { get; set; } = "Draft";

        // CC / HPI
        [MaxLength(2000)] public string? ChiefComplaint          { get; set; }
        public string? HistoryOfPresentIllness { get; set; }
        [MaxLength(2000)] public string? OcularHistory            { get; set; }
        [MaxLength(2000)] public string? OcularMedications        { get; set; }

        // Visual Acuity
        [MaxLength(20)] public string? VADistanceOD { get; set; }
        [MaxLength(20)] public string? VADistanceOS { get; set; }
        [MaxLength(20)] public string? VADistanceOU { get; set; }
        [MaxLength(20)] public string? VANearOD     { get; set; }
        [MaxLength(20)] public string? VANearOS     { get; set; }
        [MaxLength(20)] public string? VANearOU     { get; set; }
        [MaxLength(20)] public string? VAPinholeOD  { get; set; }
        [MaxLength(20)] public string? VAPinholeOS  { get; set; }
        [MaxLength(50)] public string? VAMethod     { get; set; }
        [MaxLength(50)] public string? VACorrection { get; set; }
        public bool IsVAWCC { get; set; } = false;

        // IOP
        [Column(TypeName="decimal(5,1)")] public decimal? IOPRightEye { get; set; }
        [Column(TypeName="decimal(5,1)")] public decimal? IOPLeftEye  { get; set; }
        [MaxLength(50)] public string? IOPMethod { get; set; }

        // Slit Lamp
        [MaxLength(500)] public string? LidsLashesOD         { get; set; }
        [MaxLength(500)] public string? LidsLashesOS         { get; set; }
        [MaxLength(500)] public string? ConjunctivaScleraOD  { get; set; }
        [MaxLength(500)] public string? ConjunctivaScleraOS  { get; set; }
        [MaxLength(500)] public string? CorneaOD             { get; set; }
        [MaxLength(500)] public string? CorneaOS             { get; set; }
        [MaxLength(500)] public string? AnteriorChamberOD    { get; set; }
        [MaxLength(500)] public string? AnteriorChamberOS    { get; set; }
        [MaxLength(500)] public string? IrisOD               { get; set; }
        [MaxLength(500)] public string? IrisOS               { get; set; }
        [MaxLength(500)] public string? LensOD               { get; set; }
        [MaxLength(500)] public string? LensOS               { get; set; }

        // Fundus
        public bool IsDilated { get; set; }
        [MaxLength(50)] public string? MentalStatus { get; set; }
        [MaxLength(50)] public string? ExamType     { get; set; } 
        [MaxLength(200)] public string? DilatingAgents { get; set; }
        [MaxLength(500)] public string? DiscOD         { get; set; }
        [MaxLength(500)] public string? DiscOS         { get; set; }
        [MaxLength(100)] public string? CDRatioOD      { get; set; }
        [MaxLength(100)] public string? CDRatioOS      { get; set; }
        [MaxLength(500)] public string? MaculaOD       { get; set; }
        [MaxLength(500)] public string? MaculaOS       { get; set; }
        [MaxLength(500)] public string? VesselsOD      { get; set; }
        [MaxLength(500)] public string? VesselsOS      { get; set; }
        [MaxLength(500)] public string? PeripheryOD    { get; set; }
        [MaxLength(500)] public string? PeripheryOS    { get; set; }
        [MaxLength(500)] public string? FundusOD       { get; set; }
        [MaxLength(500)] public string? FundusOS       { get; set; }

        // Assessment / Plan
        public string? Assessment     { get; set; }
        [Column("Plan")]
        public string? Plan           { get; set; }
        public string? DiagnosisCodes { get; set; } // JSON
        public string? ProcedureCodes { get; set; } // JSON

        // AI
        public string? AIGeneratedNote  { get; set; }
        public bool    AINoteAccepted   { get; set; } = false;

        // Signing
        public DateTime? SignedAt    { get; set; }
        [MaxLength(200)] public string? SignedBy { get; set; }
        public bool      IsAmended   { get; set; } = false;
        public string?   AmendmentReason { get; set; }
        public DateTime? LastAutoSavedAt { get; set; }

        public virtual Patient?         Patient      { get; set; }
        public virtual Appointment?     Appointment  { get; set; }
        public virtual ApplicationUser? Provider     { get; set; }
        public virtual PediatricsExam?  PediatricsExam { get; set; }
        public virtual RetinaExam?      RetinaExam     { get; set; }
        public virtual ICollection<ExamDiagnosis> Diagnoses  { get; set; } = new List<ExamDiagnosis>();
        public virtual ICollection<ExamProcedure> Procedures { get; set; } = new List<ExamProcedure>();
    }

    public class PediatricsExam : BaseEntity
    {
        public Guid ClinicalNoteId { get; set; }
        [MaxLength(2000)] public string? DevelopmentalHistory { get; set; }
        [MaxLength(500)]  public string? BirthHistory         { get; set; }
        public bool WasPremature    { get; set; } = false;
        public int? GestationalWeeks{ get; set; }
        [MaxLength(50)] public string? LeaSymbolsOD { get; set; }
        [MaxLength(50)] public string? LeaSymbolsOS { get; set; }
        public bool   StrabismusPresent  { get; set; } = false;
        [MaxLength(100)] public string? StrabismusType { get; set; }
        [MaxLength(200)] public string? CoverTestNear  { get; set; }
        [MaxLength(200)] public string? CoverTestDistance { get; set; }
        public bool   AmblyopiaPresent   { get; set; } = false;
        [MaxLength(50)] public string? AmblyopiaType  { get; set; }
        [MaxLength(10)] public string? AmblyopiaEye   { get; set; }
        [MaxLength(200)] public string? PatchingPlan  { get; set; }
        public bool CycloplegicPerformed { get; set; } = false;
        [MaxLength(100)] public string? CycloplegicRefractionOD { get; set; }
        [MaxLength(100)] public string? CycloplegicRefractionOS { get; set; }
        [MaxLength(50)] public string? StereopsisTitmus { get; set; }
        [MaxLength(2000)] public string? ParentEducationProvided { get; set; }
        public bool SchoolFormCompleted { get; set; } = false;
        public bool ReferralNeeded      { get; set; } = false;
        [MaxLength(500)] public string? ReferralReason { get; set; }
        public virtual ClinicalNote? ClinicalNote { get; set; }
    }

    public class RetinaExam : BaseEntity
    {
        public Guid ClinicalNoteId { get; set; }
        public bool OCTPerformed { get; set; } = false;
        [MaxLength(500)] public string? OCTFindings { get; set; }
        [Column(TypeName="decimal(6,1)")] public decimal? CentralMacularThicknessOD { get; set; }
        [Column(TypeName="decimal(6,1)")] public decimal? CentralMacularThicknessOS { get; set; }
        public bool FundusPhotoTaken { get; set; } = false;
        public bool AMDPresent { get; set; } = false;
        [MaxLength(50)] public string? AMDType  { get; set; }
        [MaxLength(50)] public string? AMDStage { get; set; }
        [MaxLength(1000)] public string? AMDFindings { get; set; }
        public bool DRPresent { get; set; } = false;
        [MaxLength(100)] public string? DRStaging { get; set; }
        public bool DMEPresent { get; set; } = false;
        [MaxLength(500)] public string? DRFindings { get; set; }
        public bool RDPresent { get; set; } = false;
        [MaxLength(50)] public string? RDType { get; set; }
        // Injections
        public bool InjectionPerformed { get; set; } = false;
        [MaxLength(100)] public string? InjectionDrug { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? InjectionDose { get; set; }
        [MaxLength(10)] public string? InjectionEye { get; set; }
        public int? InjectionSeriesNumber { get; set; }
        // Laser
        public bool LaserPerformed { get; set; } = false;
        [MaxLength(100)] public string? LaserType { get; set; }
        [MaxLength(10)] public string? LaserEye { get; set; }
        // AI
        [MaxLength(1000)] public string? AIRetinalAnalysis  { get; set; }
        [MaxLength(50)]   public string? AIDiseaseRisk      { get; set; }
        [MaxLength(200)]  public string? AIProgressionAlert { get; set; }
        public virtual ClinicalNote? ClinicalNote { get; set; }
    }

    public class ExamDiagnosis : BaseEntity
    {
        public Guid ClinicalNoteId { get; set; }
        [Required, MaxLength(20)]  public string ICD10Code   { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string Description { get; set; } = string.Empty;
        [MaxLength(50)] public string? DiagnosisType { get; set; } = "Primary";
        [MaxLength(20)] public string? Eye           { get; set; }
        public int SortOrder { get; set; } = 0;
        public virtual ClinicalNote? ClinicalNote { get; set; }
    }

    public class ExamProcedure : BaseEntity
    {
        public Guid ClinicalNoteId { get; set; }
        [Required, MaxLength(20)]  public string CPTCode      { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string Description  { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        [MaxLength(20)] public string? Eye { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? Fee { get; set; }
        public virtual ClinicalNote? ClinicalNote { get; set; }
    }

    // ── Encounter & Billing ───────────────────────────────────────────────────
    public class Encounter : BaseEntity
    {
        public Guid   PatientId     { get; set; }
        public Guid   AppointmentId { get; set; }
        [Required] public string ProviderId { get; set; } = string.Empty;
        public Guid   LocationId    { get; set; }
        public DateTime EncounterDate { get; set; }
        [MaxLength(50)]  public string? Status    { get; set; } = "Open";
        [MaxLength(100)] public string? VisitType { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? TotalCharges      { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? InsurancePayments { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? PatientBalance     { get; set; }
        [MaxLength(50)] public string? BillingStatus { get; set; }
        public virtual Patient?     Patient     { get; set; }
        public virtual ICollection<Claim> Claims { get; set; } = new List<Claim>();
    }

    public class Claim : BaseEntity
    {
        public Guid EncounterId    { get; set; }
        public Guid PatientId      { get; set; }
        public Guid InsurancePlanId{ get; set; }
        [MaxLength(100)] public string? ClaimNumber { get; set; }
        [MaxLength(50)]  public string  Status      { get; set; } = "Draft";
        public DateTime ServiceDate { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal TotalCharges        { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal InsurancePayment    { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal PatientResponsibility { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal AdjustmentAmount    { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal Balance              { get; set; } = 0;
        public DateTime? SubmittedAt { get; set; }
        public DateTime? PaidAt      { get; set; }
        [MaxLength(500)] public string? DenialReason        { get; set; }
        public bool      RequiresPriorAuth  { get; set; } = false;
        [MaxLength(100)] public string? AuthorizationNumber { get; set; }
        public string? DiagnosisCodes { get; set; } // JSON
        public string? ProcedureCodes { get; set; } // JSON
        public bool IsResubmission    { get; set; } = false;
        public int  ResubmissionCount { get; set; } = 0;
        public bool FlaggedForReview  { get; set; } = false;
        [MaxLength(500)] public string? AIAnomalyNote { get; set; }
        public virtual Encounter?     Encounter     { get; set; }
        public virtual InsurancePlan? InsurancePlan { get; set; }
        public virtual ICollection<ClaimLine> ClaimLines { get; set; } = new List<ClaimLine>();
        public virtual ICollection<Payment>   Payments   { get; set; } = new List<Payment>();
    }

    public class ClaimLine : BaseEntity
    {
        public Guid ClaimId { get; set; }
        public int  LineNumber { get; set; } = 1;
        [Required, MaxLength(20)]  public string CPTCode     { get; set; } = string.Empty;
        [MaxLength(500)] public string? Description { get; set; }
        public int Quantity { get; set; } = 1;
        [Column(TypeName="decimal(10,2)")] public decimal UnitCharge  { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal TotalCharge { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal PaidAmount  { get; set; } = 0;
        [MaxLength(20)] public string? Eye    { get; set; }
        [MaxLength(50)] public string? Status { get; set; }
        public virtual Claim? Claim { get; set; }
    }

    public class Payment : BaseEntity
    {
        public Guid ClaimId   { get; set; }
        public Guid PatientId { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal Amount { get; set; } = 0;
        [MaxLength(50)] public string? PaymentType   { get; set; }
        [MaxLength(50)] public string? PaymentMethod { get; set; }
        [MaxLength(100)] public string? ReferenceNumber { get; set; }
        public DateTime PaymentDate { get; set; }
        [MaxLength(200)] public string? PostedBy { get; set; }
        public bool IsVoided { get; set; } = false;
        public virtual Claim? Claim { get; set; }
    }

    // ── Imaging ───────────────────────────────────────────────────────────────
    public class RetinalImage : BaseEntity
    {
        public Guid  PatientId      { get; set; }
        public Guid? ClinicalNoteId { get; set; }
        public Guid? AppointmentId  { get; set; }
        [Required, MaxLength(100)] public string ImageType { get; set; } = string.Empty;
        [MaxLength(20)] public string? Eye { get; set; }
        [Required] public string StoragePath   { get; set; } = string.Empty;
        [MaxLength(500)] public string? ThumbnailPath { get; set; }
        [MaxLength(50)]  public string? MimeType      { get; set; }
        public long FileSizeBytes { get; set; } = 0;
        public bool   IsDICOM          { get; set; } = false;
        [MaxLength(100)] public string? SOPInstanceUID    { get; set; }
        [MaxLength(100)] public string? StudyInstanceUID  { get; set; }
        [MaxLength(100)] public string? Modality          { get; set; }
        [MaxLength(200)] public string? Manufacturer      { get; set; }
        [MaxLength(200)] public string? DeviceModel       { get; set; }
        public DateTime CapturedAt { get; set; }
        [MaxLength(200)] public string? CapturedBy    { get; set; }
        [MaxLength(2000)] public string? Interpretation { get; set; }
        public bool      IsReviewed  { get; set; } = false;
        [MaxLength(200)] public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public bool      AIAnalysisPerformed { get; set; } = false;
        [MaxLength(1000)] public string? AIFindings       { get; set; }
        [MaxLength(100)]  public string? AIDiseaseDetected{ get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? AIConfidenceScore { get; set; }
        public DateTime? AIAnalyzedAt { get; set; }
        public string?   Annotations  { get; set; } // JSON
        [MaxLength(50)] public string? Status { get; set; } = "Active";
        public bool IsKeyImage { get; set; } = false;
        public virtual Patient? Patient { get; set; }
        public virtual ICollection<ImageAnnotation> ImageAnnotations { get; set; } = new List<ImageAnnotation>();
    }

    public class ImageAnnotation : BaseEntity
    {
        public Guid RetinalImageId { get; set; }
        [Required, MaxLength(50)] public string AnnotationType { get; set; } = string.Empty;
        [Required] public string AnnotationData { get; set; } = "{}"; // JSON coords
        [MaxLength(500)] public string? Label  { get; set; }
        [MaxLength(50)]  public string? Color  { get; set; }
        [MaxLength(200)] public string? CreatedByUser { get; set; }
        public virtual RetinalImage? RetinalImage { get; set; }
    }

    // ── Integration ───────────────────────────────────────────────────────────
    public class HL7Message : BaseEntity
    {
        [Required, MaxLength(20)]  public string MessageType     { get; set; } = string.Empty;
        [Required, MaxLength(50)]  public string EventCode       { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string MessageControlId{ get; set; } = string.Empty;
        [Required] public string RawMessage  { get; set; } = string.Empty;
        public string? ParsedJson { get; set; }
        [MaxLength(50)]  public string Direction           { get; set; } = "Inbound";
        [MaxLength(200)] public string? SendingApplication { get; set; }
        [MaxLength(200)] public string? SendingFacility    { get; set; }
        [MaxLength(50)]  public string  Status             { get; set; } = "Received";
        public int      RetryCount    { get; set; } = 0;
        public DateTime? LastRetryAt  { get; set; }
        [MaxLength(2000)] public string? ErrorMessage { get; set; }
        public bool     IsDeadLetter  { get; set; } = false;
        [MaxLength(100)] public string? PatientMRN    { get; set; }
        public Guid?    PatientId     { get; set; }
        public DateTime ReceivedAt    { get; set; } = DateTime.UtcNow;
        public DateTime? ProcessedAt  { get; set; }
        public Guid?    PracticeId    { get; set; }
    }

    public class FHIRResource : BaseEntity
    {
        [Required, MaxLength(100)] public string ResourceType { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string FHIRId       { get; set; } = string.Empty;
        [MaxLength(50)] public string? VersionId { get; set; }
        [Required] public string ResourceJson { get; set; } = "{}";
        [MaxLength(50)] public string  Direction  { get; set; } = "Inbound";
        [MaxLength(50)] public string? Status     { get; set; } = "Active";
        [MaxLength(100)] public string? PatientRef { get; set; }
        public bool     IsValid           { get; set; } = true;
        [MaxLength(2000)] public string? ValidationErrors { get; set; }
        public Guid?    PracticeId        { get; set; }
    }

    public class IntegrationEndpoint : BaseEntity
    {
        public Guid PracticeId { get; set; }
        [Required, MaxLength(200)] public string Name             { get; set; } = string.Empty;
        [Required, MaxLength(50)]  public string IntegrationType  { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string EndpointUrl      { get; set; } = string.Empty;
        [MaxLength(50)] public string? AuthType  { get; set; }
        public string?  Credentials { get; set; } // Encrypted JSON
        [MaxLength(50)] public string? Direction { get; set; }
        public bool     IsActive        { get; set; } = true;
        public int      MaxRetries      { get; set; } = 3;
        public int      TimeoutSeconds  { get; set; } = 30;
        public string?  MessageTypes    { get; set; } // JSON array
        public string?  MappingRules    { get; set; } // JSON
        [MaxLength(50)] public string? Status { get; set; } = "Active";
        public DateTime? LastSuccessAt  { get; set; }
        public DateTime? LastFailureAt  { get; set; }
        [MaxLength(500)] public string? LastError { get; set; }
        public long TotalMessagesSent     { get; set; } = 0;
        public long TotalMessagesReceived { get; set; } = 0;
        public long TotalErrors           { get; set; } = 0;
    }

    // ── Audit ─────────────────────────────────────────────────────────────────
    public class AuditLog : BaseEntity
    {
        [Required] public string UserId   { get; set; } = string.Empty;
        [MaxLength(100)] public string? UserName   { get; set; }
        [Required, MaxLength(100)] public string Action { get; set; } = string.Empty;
        [MaxLength(100)] public string? EntityType { get; set; }
        [MaxLength(200)] public string? EntityId   { get; set; }
        [MaxLength(50)]  public string? Module     { get; set; }
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
        [MaxLength(50)]  public string? IpAddress  { get; set; }
        [MaxLength(500)] public string? UserAgent  { get; set; }
        [MaxLength(50)]  public string? Severity   { get; set; } = "Info";
        public bool     IsPhiAccess  { get; set; } = false;
        public bool     IsSuspicious { get; set; } = false;
        public DateTime Timestamp    { get; set; } = DateTime.UtcNow;
        public Guid?    PracticeId   { get; set; }
        public virtual ApplicationUser? User { get; set; }
    }

    // ── Provider Schedule ─────────────────────────────────────────────────────
    public class ProviderSchedule : BaseEntity
    {
        [Required] public string ProviderId { get; set; } = string.Empty;
        public Guid LocationId { get; set; }
        public string ScheduleJson { get; set; } = "{}"; // JSON time blocks
        public int DefaultAppointmentLengthMinutes { get; set; } = 20;
        public int BufferTimeMinutes { get; set; } = 5;
        public bool IsActive { get; set; } = true;
        public virtual ApplicationUser? Provider { get; set; }
    }
}
