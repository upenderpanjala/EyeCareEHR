using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

// ═══════════════════════════════════════════════════════════════════════════
//  EyeCare EHR — Enterprise Module Entities
//  All modules: Surgery/ASC, Pharmacy, PMS, Retail/POS, Diagnostics,
//               CDSS, RCM, Telemedicine, Patient Portal, HIS
// ═══════════════════════════════════════════════════════════════════════════
namespace EyeCareEHR.Core.Entities
{
    // ════════════════════════════════════════════════════════════════════════
    // MODULE 1: AMBULATORY SURGICAL CENTER (ASC)
    // ════════════════════════════════════════════════════════════════════════

    public class SurgicalCase : BaseEntity
    {
        public Guid   PatientId     { get; set; }
        public Guid   AppointmentId { get; set; }
        [Required] public string SurgeonId { get; set; } = string.Empty;
        public string? AnesthesiologistId  { get; set; }
        public Guid   OperatingRoomId     { get; set; }
        [Required, MaxLength(200)] public string ProcedureName { get; set; } = string.Empty;
        [MaxLength(20)]  public string? CPTCode           { get; set; }
        [MaxLength(20)]  public string? ICD10Code         { get; set; }
        [MaxLength(20)]  public string? LateralityEye     { get; set; } // OD/OS/OU
        [MaxLength(50)]  public string  Status            { get; set; } = "Scheduled";
        public DateTime ScheduledDate                     { get; set; }
        public DateTime? ActualStartTime                  { get; set; }
        public DateTime? ActualEndTime                    { get; set; }
        public int? DurationMinutes                       { get; set; }
        // Surgeon preference card
        public Guid?    PreferenceCardId                  { get; set; }
        // Pre-op
        [MaxLength(2000)] public string? PreOpDiagnosis   { get; set; }
        [MaxLength(2000)] public string? PreOpInstructions{ get; set; }
        public bool PreOpClearanceObtained                { get; set; } = false;
        public DateTime? PreOpClearanceDate               { get; set; }
        // Intra-op
        [MaxLength(2000)] public string? IntraOpNotes     { get; set; }
        [MaxLength(500)]  public string? ImplantDetails   { get; set; }
        [Column(TypeName="decimal(8,2)")] public decimal? ImplantPower { get; set; }
        [MaxLength(100)]  public string? ImplantLotNumber { get; set; }
        // Post-op
        [MaxLength(2000)] public string? PostOpInstructions { get; set; }
        [MaxLength(500)]  public string? PostOpMedications  { get; set; }
        public DateTime? DischargeTime                    { get; set; }
        [MaxLength(50)]   public string? DischargeStatus  { get; set; }
        // Complications
        public bool ComplicationOccurred                  { get; set; } = false;
        [MaxLength(1000)] public string? ComplicationDetails { get; set; }
        // Anesthesia
        [MaxLength(50)]   public string? AnesthesiaType  { get; set; }
        [MaxLength(500)]  public string? AnesthesiaNotes { get; set; }
        // Consent
        public bool ConsentSigned                         { get; set; } = false;
        public DateTime? ConsentDate                      { get; set; }
        // Billing
        [Column(TypeName="decimal(10,2)")] public decimal? FacilityFee    { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? SurgeonFee     { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? AnesthesiaFee  { get; set; }
        public Guid? PracticeId                           { get; set; }

        public virtual Patient?          Patient         { get; set; }
        public virtual OperatingRoom?    OperatingRoom   { get; set; }
        public virtual SurgeonPreferenceCard? PreferenceCard { get; set; }
        public virtual ICollection<SurgicalCaseItem> Items { get; set; } = new List<SurgicalCaseItem>();
    }

    public class OperatingRoom : BaseEntity
    {
        public Guid PracticeId { get; set; }
        [Required, MaxLength(100)] public string Name     { get; set; } = string.Empty;
        [MaxLength(50)]  public string? RoomType          { get; set; } // Main/Laser/Minor
        [MaxLength(50)]  public string? Status            { get; set; } = "Available";
        public bool IsActive                              { get; set; } = true;
        public string? EquipmentJson                      { get; set; } // JSON list
        public virtual ICollection<SurgicalCase> Cases   { get; set; } = new List<SurgicalCase>();
    }

    public class SurgeonPreferenceCard : BaseEntity
    {
        [Required] public string SurgeonId              { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string ProcedureName { get; set; } = string.Empty;
        public string SuppliesJson                       { get; set; } = "[]"; // JSON
        public string MedicationsJson                    { get; set; } = "[]"; // JSON
        public string EquipmentSettingsJson              { get; set; } = "{}"; // JSON
        [MaxLength(2000)] public string? SpecialInstructions { get; set; }
        public bool IsDefault                            { get; set; } = false;
        public Guid? PracticeId                          { get; set; }
    }

    public class SurgicalCaseItem : BaseEntity
    {
        public Guid SurgicalCaseId                       { get; set; }
        public Guid? InventoryItemId                     { get; set; }
        [Required, MaxLength(200)] public string ItemName { get; set; } = string.Empty;
        [MaxLength(50)] public string? ItemType          { get; set; } // Supply/Implant/Drug
        [MaxLength(50)] public string? LotNumber         { get; set; }
        public int Quantity                              { get; set; } = 1;
        [Column(TypeName="decimal(10,2)")] public decimal? UnitCost { get; set; }
        public bool IsImplant                            { get; set; } = false;
        public virtual SurgicalCase? SurgicalCase        { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 2: E-PRESCRIBING & PHARMACY
    // ════════════════════════════════════════════════════════════════════════

    public class Prescription : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        [Required] public string PrescriberId { get; set; } = string.Empty;
        public Guid?  ClinicalNoteId { get; set; }
        public Guid?  AppointmentId  { get; set; }
        [Required, MaxLength(200)] public string DrugName    { get; set; } = string.Empty;
        [MaxLength(50)]  public string? NDCCode              { get; set; }
        [MaxLength(100)] public string? Strength             { get; set; }
        [MaxLength(50)]  public string? DosageForm           { get; set; }
        [MaxLength(100)] public string? Directions           { get; set; }
        public int    Quantity                               { get; set; } = 1;
        [MaxLength(50)]  public string? QuantityUnit         { get; set; }
        public int    Refills                                { get; set; } = 0;
        public bool   IsControlledSubstance                  { get; set; } = false;
        public bool   IsOphthalmicDrop                       { get; set; } = false;
        [MaxLength(10)]  public string? Eye                  { get; set; } // OD/OS/OU
        [MaxLength(200)] public string? DropsPerDay          { get; set; }
        [MaxLength(2000)] public string? SpecialInstructions  { get; set; }
        [MaxLength(200)] public string? PharmacyName         { get; set; }
        [MaxLength(200)] public string? PharmacyNCPDPId      { get; set; }
        [MaxLength(50)]  public string  Status               { get; set; } = "Pending";
        public DateTime PrescribedDate                       { get; set; } = DateTime.UtcNow;
        public DateTime? ExpiryDate                          { get; set; }
        public DateTime? SentToPharmacyAt                    { get; set; }
        public DateTime? FilledAt                            { get; set; }
        public bool   IsElectronic                           { get; set; } = true;
        [MaxLength(100)] public string? ControlledSubstanceDEA { get; set; }
        public Guid?  PracticeId                             { get; set; }
        public virtual Patient? Patient                      { get; set; }
    }

    public class PharmacyDrug : BaseEntity
    {
        public Guid? PracticeId                              { get; set; }
        [Required, MaxLength(200)] public string DrugName    { get; set; } = string.Empty;
        [MaxLength(50)]  public string? NDCCode              { get; set; }
        [MaxLength(100)] public string? GenericName          { get; set; }
        [MaxLength(100)] public string? Manufacturer         { get; set; }
        [MaxLength(50)]  public string? DosageForm           { get; set; }
        [MaxLength(50)]  public string? Strength             { get; set; }
        [MaxLength(50)]  public string? DrugClass            { get; set; }
        public bool   IsControlled                           { get; set; } = false;
        public bool   IsOphthalmic                           { get; set; } = false;
        public bool   RequiresPriorAuth                      { get; set; } = false;
        [Column(TypeName="decimal(10,2)")] public decimal? UnitCost { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? RetailPrice { get; set; }
        public int    StockQuantity                          { get; set; } = 0;
        public int    ReorderPoint                           { get; set; } = 10;
        public bool   IsActive                               { get; set; } = true;
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 3: PRACTICE MANAGEMENT SYSTEM (PMS)
    // ════════════════════════════════════════════════════════════════════════

    public class PatientIntakeForm : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  AppointmentId  { get; set; }
        [MaxLength(100)] public string  FormType    { get; set; } = "NewPatient";
        [MaxLength(50)]  public string  Status      { get; set; } = "Pending";
        public string  FormDataJson                 { get; set; } = "{}";
        public DateTime? SentAt                     { get; set; }
        public DateTime? CompletedAt                { get; set; }
        public DateTime? ExpiresAt                  { get; set; }
        [MaxLength(200)] public string? CompletedBy { get; set; }
        public bool IsVerified                      { get; set; } = false;
        public Guid? PracticeId                     { get; set; }
        public virtual Patient? Patient             { get; set; }
    }

    public class WaitlistEntry : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid   PracticeId     { get; set; }
        public string? PreferredProviderId          { get; set; }
        [MaxLength(100)] public string AppointmentType { get; set; } = string.Empty;
        [MaxLength(50)]  public string  Priority    { get; set; } = "Normal";
        public DateTime? PreferredDateFrom          { get; set; }
        public DateTime? PreferredDateTo            { get; set; }
        public string? PreferredTimesJson           { get; set; }
        [MaxLength(500)] public string? Notes       { get; set; }
        [MaxLength(50)]  public string  Status      { get; set; } = "Waiting";
        public DateTime? OfferedAt                  { get; set; }
        public DateTime? BookedAt                   { get; set; }
        public Guid? BookedAppointmentId            { get; set; }
        public virtual Patient? Patient             { get; set; }
    }

    public class SMSReminder : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  AppointmentId  { get; set; }
        [MaxLength(20)]  public string  Phone      { get; set; } = string.Empty;
        [MaxLength(500)] public string  Message    { get; set; } = string.Empty;
        [MaxLength(50)]  public string  ReminderType{ get; set; } = "Appointment";
        [MaxLength(50)]  public string  Status     { get; set; } = "Pending";
        public DateTime ScheduledFor               { get; set; }
        public DateTime? SentAt                    { get; set; }
        [MaxLength(200)] public string? ProviderMessageId { get; set; }
        [MaxLength(500)] public string? ErrorMessage      { get; set; }
        public int RetryCount                      { get; set; } = 0;
        public Guid? PracticeId                    { get; set; }
        public virtual Patient? Patient            { get; set; }
    }

    public class QueueEntry : BaseEntity
    {
        public Guid   AppointmentId  { get; set; }
        public Guid   PatientId      { get; set; }
        public Guid   LocationId     { get; set; }
        [MaxLength(50)] public string  Stage      { get; set; } = "CheckIn"; // CheckIn/Triage/Doctor/Checkout
        [MaxLength(50)] public string  Status     { get; set; } = "Waiting";
        public int    QueuePosition               { get; set; } = 0;
        public DateTime CheckedInAt               { get; set; } = DateTime.UtcNow;
        public DateTime? CalledAt                 { get; set; }
        public DateTime? SeenAt                   { get; set; }
        public int? WaitMinutes                   { get; set; }
        [MaxLength(50)] public string? Room       { get; set; }
        public virtual Patient? Patient           { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 4: TELEMEDICINE
    // ════════════════════════════════════════════════════════════════════════

    public class TelemedicineSession : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        [Required] public string ProviderId       { get; set; } = string.Empty;
        public Guid?  AppointmentId               { get; set; }
        [MaxLength(50)]  public string  SessionType { get; set; } = "Consultation"; // PreOp/PostOp/FollowUp
        [MaxLength(50)]  public string  Status     { get; set; } = "Scheduled";
        public DateTime ScheduledAt               { get; set; }
        public DateTime? StartedAt                { get; set; }
        public DateTime? EndedAt                  { get; set; }
        public int? DurationMinutes               { get; set; }
        [MaxLength(500)] public string? MeetingUrl { get; set; }
        [MaxLength(100)] public string? MeetingId  { get; set; }
        [MaxLength(100)] public string? MeetingPassword { get; set; }
        [MaxLength(50)]  public string? VideoProvider  { get; set; } // Zoom/Teams/Custom
        [MaxLength(2000)] public string? SessionNotes  { get; set; }
        public bool PatientConsentGiven            { get; set; } = false;
        public bool IsRecorded                     { get; set; } = false;
        [MaxLength(500)] public string? RecordingUrl   { get; set; }
        public Guid? PracticeId                   { get; set; }
        public virtual Patient? Patient           { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 5: PATIENT PORTAL
    // ════════════════════════════════════════════════════════════════════════

    public class PatientPortalAccount : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        [Required, MaxLength(200)] public string Email    { get; set; } = string.Empty;
        [MaxLength(200)] public string? PasswordHash      { get; set; }
        public bool   IsActive                            { get; set; } = true;
        public bool   IsVerified                          { get; set; } = false;
        public DateTime? VerifiedAt                       { get; set; }
        public DateTime? LastLoginAt                      { get; set; }
        public bool   TwoFactorEnabled                    { get; set; } = false;
        [MaxLength(20)]  public string? MFAPhone          { get; set; }
        // Notification prefs
        public bool   EmailNotifications                  { get; set; } = true;
        public bool   SMSNotifications                    { get; set; } = true;
        public bool   AppointmentReminders                { get; set; } = true;
        public bool   LabResultNotifications              { get; set; } = true;
        // Portal access flags
        public bool   CanViewClinicalNotes                { get; set; } = true;
        public bool   CanViewLabResults                   { get; set; } = true;
        public bool   CanRequestRefills                   { get; set; } = true;
        public bool   CanScheduleAppointments             { get; set; } = true;
        public bool   CanMessageProvider                  { get; set; } = true;
        public virtual Patient? Patient                   { get; set; }
    }

    public class SecureMessage : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public string? ProviderId    { get; set; }
        [Required, MaxLength(200)] public string Subject { get; set; } = string.Empty;
        [Required] public string Body                    { get; set; } = string.Empty;
        [MaxLength(50)] public string Direction          { get; set; } = "PatientToProvider";
        [MaxLength(50)] public string Status             { get; set; } = "Unread";
        public bool   IsUrgent                           { get; set; } = false;
        public DateTime? ReadAt                          { get; set; }
        [MaxLength(200)] public string? ReadBy           { get; set; }
        public Guid?  ParentMessageId                    { get; set; }
        public Guid?  AppointmentId                      { get; set; }
        public Guid? PracticeId                          { get; set; }
        public virtual Patient? Patient                  { get; set; }
    }

    public class PatientSelfScheduleRequest : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        [MaxLength(100)] public string AppointmentType   { get; set; } = string.Empty;
        public string? PreferredProviderId               { get; set; }
        public Guid?  LocationId                         { get; set; }
        public DateTime? PreferredDate                   { get; set; }
        [MaxLength(50)]  public string? PreferredTime    { get; set; }
        [MaxLength(500)] public string? Reason           { get; set; }
        [MaxLength(50)]  public string  Status           { get; set; } = "Pending";
        public Guid?  BookedAppointmentId                { get; set; }
        [MaxLength(500)] public string? StaffNotes       { get; set; }
        public DateTime? ReviewedAt                      { get; set; }
        [MaxLength(200)] public string? ReviewedBy       { get; set; }
        public virtual Patient? Patient                  { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 6: OPTICAL POS & RETAIL
    // ════════════════════════════════════════════════════════════════════════

    public class OpticalOrder : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  PracticeId     { get; set; }
        public string? PrescriberId  { get; set; }
        [MaxLength(50)]  public string  OrderType  { get; set; } = "Glasses"; // Glasses/ContactLens/Sunglasses
        [MaxLength(50)]  public string  Status     { get; set; } = "Draft";
        // Rx
        [Column(TypeName="decimal(5,2)")] public decimal? OD_Sphere   { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OD_Cylinder { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OD_Axis     { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OD_Add      { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OS_Sphere   { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OS_Cylinder { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OS_Axis     { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? OS_Add      { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? PD          { get; set; }
        // Frame
        [MaxLength(200)] public string? FrameBrand   { get; set; }
        [MaxLength(200)] public string? FrameModel   { get; set; }
        [MaxLength(50)]  public string? FrameColor   { get; set; }
        [MaxLength(50)]  public string? FrameSize    { get; set; }
        [MaxLength(50)]  public string? LensType     { get; set; }
        [MaxLength(100)] public string? LensCoating  { get; set; }
        [MaxLength(100)] public string? LensMaterial { get; set; }
        // Contacts
        [MaxLength(200)] public string? ContactBrand { get; set; }
        [MaxLength(50)]  public string? ContactType  { get; set; }
        public int?    ContactBoxes                  { get; set; }
        // Financials
        [Column(TypeName="decimal(10,2)")] public decimal SubTotal        { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal InsuranceCoverage { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal PatientDue       { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal AmountPaid       { get; set; } = 0;
        [MaxLength(50)] public string? PaymentMethod                       { get; set; }
        // Status
        public DateTime? OrderedAt                   { get; set; }
        public DateTime? DispensedAt                 { get; set; }
        [MaxLength(200)] public string? DispensedBy  { get; set; }
        public bool IsInsuranceClaimed               { get; set; } = false;
        public virtual Patient? Patient              { get; set; }
        public virtual ICollection<OpticalOrderItem> Items { get; set; } = new List<OpticalOrderItem>();
    }

    public class OpticalOrderItem : BaseEntity
    {
        public Guid   OpticalOrderId { get; set; }
        public Guid?  InventoryItemId{ get; set; }
        [Required, MaxLength(200)] public string Description { get; set; } = string.Empty;
        [MaxLength(50)] public string? ItemType              { get; set; }
        public int    Quantity                               { get; set; } = 1;
        [Column(TypeName="decimal(10,2)")] public decimal UnitPrice { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal Total     { get; set; } = 0;
        public virtual OpticalOrder? OpticalOrder            { get; set; }
    }

    public class InventoryItem : BaseEntity
    {
        public Guid?  PracticeId    { get; set; }
        [Required, MaxLength(200)] public string Name       { get; set; } = string.Empty;
        [MaxLength(100)] public string? SKU                 { get; set; }
        [MaxLength(100)] public string? Barcode             { get; set; }
        [MaxLength(100)] public string  Category            { get; set; } = string.Empty;
        [MaxLength(50)]  public string? SubCategory         { get; set; }
        [MaxLength(200)] public string? Brand               { get; set; }
        [MaxLength(200)] public string? Supplier            { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal CostPrice   { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal RetailPrice { get; set; } = 0;
        public int    QuantityOnHand                        { get; set; } = 0;
        public int    ReorderPoint                          { get; set; } = 5;
        public int    ReorderQuantity                       { get; set; } = 20;
        public bool   IsActive                              { get; set; } = true;
        public bool   IsConsumable                          { get; set; } = false;
        public bool   RequiresLotTracking                   { get; set; } = false;
        public DateTime? ExpiryDate                         { get; set; }
        [MaxLength(100)] public string? LotNumber           { get; set; }
        [MaxLength(500)] public string? Notes               { get; set; }
    }

    public class POSTransaction : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  OpticalOrderId { get; set; }
        public Guid?  PracticeId     { get; set; }
        [MaxLength(100)] public string TransactionNumber   { get; set; } = string.Empty;
        [MaxLength(50)]  public string  Status             { get; set; } = "Completed";
        [Column(TypeName="decimal(10,2)")] public decimal SubTotal   { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal TaxAmount  { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal Discount   { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal Total      { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal AmountPaid { get; set; } = 0;
        [Column(TypeName="decimal(10,2)")] public decimal ChangeDue  { get; set; } = 0;
        [MaxLength(50)]  public string? PaymentMethod      { get; set; }
        [MaxLength(100)] public string? ReferenceNumber    { get; set; }
        public DateTime TransactionDate                    { get; set; } = DateTime.UtcNow;
        [MaxLength(200)] public string? ProcessedBy        { get; set; }
        public bool IsVoided                               { get; set; } = false;
        [MaxLength(500)] public string? VoidReason         { get; set; }
        public virtual Patient? Patient                    { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 7: DIAGNOSTIC EQUIPMENT INTEGRATION
    // ════════════════════════════════════════════════════════════════════════

    public class DiagnosticOrder : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  ClinicalNoteId { get; set; }
        public Guid?  AppointmentId  { get; set; }
        [Required] public string OrderingProviderId       { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string TestName { get; set; } = string.Empty;
        [MaxLength(100)] public string? TestCode          { get; set; }
        [MaxLength(50)]  public string  EquipmentType     { get; set; } = string.Empty; // OCT/Topography/VisualField/RetinalCamera/AutoRefractor
        [MaxLength(20)]  public string? Eye               { get; set; }
        [MaxLength(50)]  public string  Status            { get; set; } = "Ordered";
        [MaxLength(500)] public string? ClinicalIndication{ get; set; }
        public DateTime OrderedAt                         { get; set; } = DateTime.UtcNow;
        public DateTime? PerformedAt                      { get; set; }
        [MaxLength(200)] public string? PerformedBy       { get; set; }
        public Guid?  ResultId                            { get; set; }
        public bool   IsUrgent                            { get; set; } = false;
        public Guid?  PracticeId                          { get; set; }
        public virtual Patient? Patient                   { get; set; }
        public virtual DiagnosticResult? Result           { get; set; }
    }

    public class DiagnosticResult : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  DiagnosticOrderId { get; set; }
        public Guid?  AppointmentId   { get; set; }
        [Required, MaxLength(200)] public string TestName { get; set; } = string.Empty;
        [MaxLength(50)]  public string  EquipmentType     { get; set; } = string.Empty;
        [MaxLength(200)] public string? EquipmentModel    { get; set; }
        [MaxLength(200)] public string? EquipmentSerial   { get; set; }
        [MaxLength(20)]  public string? Eye               { get; set; }
        public DateTime PerformedAt                       { get; set; }
        // Result data (DICOM / proprietary)
        public string? RawDataJson                        { get; set; }
        public string? MeasurementsJson                   { get; set; }
        // Key measurements (common across equipment types)
        [Column(TypeName="decimal(8,3)")] public decimal? MeasurementValue1 { get; set; }
        [Column(TypeName="decimal(8,3)")] public decimal? MeasurementValue2 { get; set; }
        [Column(TypeName="decimal(8,3)")] public decimal? MeasurementValue3 { get; set; }
        [MaxLength(50)] public string? MeasurementUnit    { get; set; }
        // Image/file storage
        public string? ImageStoragePath                   { get; set; }
        [MaxLength(200)] public string? DICOMStudyUID     { get; set; }
        [MaxLength(200)] public string? DICOMSeriesUID    { get; set; }
        // Interpretation
        [MaxLength(2000)] public string? Interpretation   { get; set; }
        [MaxLength(50)]   public string? NormalAbnormal   { get; set; }
        public bool   IsReviewed                          { get; set; } = false;
        [MaxLength(200)] public string? ReviewedBy        { get; set; }
        public DateTime? ReviewedAt                       { get; set; }
        // AI analysis
        public bool   AIAnalysisPerformed                 { get; set; } = false;
        [MaxLength(1000)] public string? AIFindings       { get; set; }
        [Column(TypeName="decimal(5,2)")] public decimal? AIConfidence { get; set; }
        public Guid? PracticeId                           { get; set; }
        public virtual Patient? Patient                   { get; set; }
        public virtual DiagnosticOrder? Order             { get; set; }
    }

    public class DiagnosticEquipment : BaseEntity
    {
        public Guid   PracticeId    { get; set; }
        public Guid?  LocationId    { get; set; }
        [Required, MaxLength(200)] public string Name       { get; set; } = string.Empty;
        [MaxLength(100)] public string  EquipmentType       { get; set; } = string.Empty;
        [MaxLength(200)] public string? Manufacturer        { get; set; }
        [MaxLength(200)] public string? Model               { get; set; }
        [MaxLength(100)] public string? SerialNumber        { get; set; }
        [MaxLength(50)]  public string? Status              { get; set; } = "Active";
        public DateTime? LastCalibrationDate                { get; set; }
        public DateTime? NextMaintenanceDate                { get; set; }
        [MaxLength(50)]  public string? IntegrationProtocol { get; set; } // DICOM/HL7/Proprietary
        [MaxLength(200)] public string? IntegrationEndpoint { get; set; }
        [MaxLength(50)]  public string? AETitle             { get; set; } // DICOM AE Title
        public bool   IsConnected                           { get; set; } = false;
        public DateTime? LastConnectedAt                    { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 8: CLINICAL DECISION SUPPORT (CDSS)
    // ════════════════════════════════════════════════════════════════════════

    public class ClinicalAlert : BaseEntity
    {
        public Guid   PatientId      { get; set; }
        public Guid?  ClinicalNoteId { get; set; }
        public Guid?  AppointmentId  { get; set; }
        [Required] public string TriggeredForProviderId   { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string AlertType { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string Title     { get; set; } = string.Empty;
        [Required] public string Description               { get; set; } = string.Empty;
        [MaxLength(50)] public string Severity             { get; set; } = "Warning"; // Info/Warning/Critical
        [MaxLength(200)] public string? RecommendedAction  { get; set; }
        [MaxLength(100)] public string? EvidenceSource     { get; set; }
        public bool   IsAIGenerated                        { get; set; } = false;
        [Column(TypeName="decimal(5,2)")] public decimal? ConfidenceScore { get; set; }
        public bool   IsAcknowledged                       { get; set; } = false;
        [MaxLength(200)] public string? AcknowledgedBy     { get; set; }
        public DateTime? AcknowledgedAt                    { get; set; }
        [MaxLength(500)] public string? OverrideReason     { get; set; }
        public bool   IsOverridden                         { get; set; } = false;
        public Guid?  PracticeId                           { get; set; }
        public virtual Patient? Patient                    { get; set; }
    }

    public class CDSSRule : BaseEntity
    {
        public Guid?  PracticeId    { get; set; }
        [Required, MaxLength(200)] public string Name       { get; set; } = string.Empty;
        [MaxLength(500)] public string? Description         { get; set; }
        [MaxLength(100)] public string  Category            { get; set; } = string.Empty; // DrugInteraction/DiseaseScreening/FollowUp
        public string  ConditionJson                        { get; set; } = "{}"; // JSON rule conditions
        public string  ActionJson                           { get; set; } = "{}"; // JSON actions
        [MaxLength(50)]  public string  Severity            { get; set; } = "Warning";
        public bool   IsActive                              { get; set; } = true;
        public bool   RequiresOverrideReason                { get; set; } = false;
        public int    Priority                              { get; set; } = 50;
        [MaxLength(200)] public string? EvidenceSource      { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 9: REVENUE CYCLE MANAGEMENT (RCM) EXTENSIONS
    // ════════════════════════════════════════════════════════════════════════

    public class EligibilityCheck : BaseEntity
    {
        public Guid   PatientId         { get; set; }
        public Guid   PatientInsuranceId{ get; set; }
        public Guid?  AppointmentId     { get; set; }
        [MaxLength(50)]  public string  Status      { get; set; } = "Pending";
        public DateTime RequestedAt                 { get; set; } = DateTime.UtcNow;
        public DateTime? ReceivedAt                 { get; set; }
        public bool   IsEligible                    { get; set; } = false;
        [Column(TypeName="decimal(10,2)")] public decimal? CopayAmount      { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? DeductibleAmount  { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? DeductibleMet     { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? OutOfPocketMax    { get; set; }
        [Column(TypeName="decimal(10,2)")] public decimal? OutOfPocketMet   { get; set; }
        public bool   VisionBenefitAvailable        { get; set; } = false;
        public string? BenefitDetailsJson           { get; set; }
        [MaxLength(500)] public string? RawResponse { get; set; }
        [MaxLength(200)] public string? TransactionId{ get; set; }
        public bool   IsAutoVerified                { get; set; } = false;
        public Guid?  PracticeId                    { get; set; }
        public virtual Patient? Patient             { get; set; }
    }

    public class PriorAuthRequest : BaseEntity
    {
        public Guid   PatientId         { get; set; }
        public Guid   PatientInsuranceId{ get; set; }
        public Guid?  ClaimId           { get; set; }
        [MaxLength(20)]  public string? CPTCode            { get; set; }
        [MaxLength(20)]  public string? ICD10Code          { get; set; }
        [MaxLength(200)] public string? ProcedureDescription { get; set; }
        [MaxLength(50)]  public string  Status             { get; set; } = "Pending";
        public DateTime RequestedAt                        { get; set; } = DateTime.UtcNow;
        public DateTime? SubmittedAt                       { get; set; }
        public DateTime? DecisionDate                      { get; set; }
        [MaxLength(100)] public string? AuthorizationNumber { get; set; }
        public DateTime? AuthEffectiveDate                 { get; set; }
        public DateTime? AuthExpiryDate                    { get; set; }
        public int? ApprovedUnits                          { get; set; }
        [MaxLength(1000)] public string? DenialReason      { get; set; }
        [MaxLength(1000)] public string? ClinicalNotes     { get; set; }
        public bool IsUrgent                               { get; set; } = false;
        public Guid? PracticeId                            { get; set; }
        public virtual Patient? Patient                    { get; set; }
    }

    public class MedicalCodingSuggestion : BaseEntity
    {
        public Guid   ClinicalNoteId   { get; set; }
        [MaxLength(20)]  public string  CodeType   { get; set; } = "ICD10"; // ICD10/CPT/HCPCS
        [MaxLength(20)]  public string  Code       { get; set; } = string.Empty;
        [MaxLength(500)] public string  Description{ get; set; } = string.Empty;
        [Column(TypeName="decimal(5,2)")] public decimal ConfidenceScore { get; set; } = 0;
        public bool   IsAccepted                   { get; set; } = false;
        public bool   IsRejected                   { get; set; } = false;
        public bool   IsAIGenerated                { get; set; } = true;
        [MaxLength(500)] public string? Rationale  { get; set; }
        public virtual ClinicalNote? ClinicalNote  { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════
    // MODULE 10: HOSPITAL INFORMATION SYSTEM (HIS) / ADMIN
    // ════════════════════════════════════════════════════════════════════════

    public class StaffSchedule : BaseEntity
    {
        public Guid   PracticeId    { get; set; }
        public Guid?  LocationId    { get; set; }
        [Required] public string StaffId              { get; set; } = string.Empty;
        [MaxLength(50)] public string  ShiftType      { get; set; } = "Regular";
        public DateTime ShiftStart                    { get; set; }
        public DateTime ShiftEnd                      { get; set; }
        [MaxLength(50)] public string  Status         { get; set; } = "Scheduled";
        public bool   IsOnCall                        { get; set; } = false;
        [MaxLength(500)] public string? Notes         { get; set; }
        public bool   IsApproved                      { get; set; } = false;
        [MaxLength(200)] public string? ApprovedBy    { get; set; }
    }

    public class PerformanceReport : BaseEntity
    {
        public Guid   PracticeId    { get; set; }
        public Guid?  LocationId    { get; set; }
        public string? ProviderId   { get; set; }
        [MaxLength(50)] public string ReportType     { get; set; } = string.Empty;
        [MaxLength(50)] public string PeriodType     { get; set; } = "Monthly";
        public DateTime PeriodStart                  { get; set; }
        public DateTime PeriodEnd                    { get; set; }
        public string MetricsJson                    { get; set; } = "{}";
        [MaxLength(50)] public string Status         { get; set; } = "Draft";
        public DateTime? GeneratedAt                 { get; set; }
        [MaxLength(200)] public string? GeneratedBy  { get; set; }
    }

    public class SystemAuditEvent : BaseEntity
    {
        public Guid?  PracticeId    { get; set; }
        [MaxLength(100)] public string EventType      { get; set; } = string.Empty;
        [MaxLength(100)] public string Module         { get; set; } = string.Empty;
        [MaxLength(200)] public string? UserId        { get; set; }
        [MaxLength(200)] public string? UserName      { get; set; }
        [MaxLength(100)] public string? EntityType    { get; set; }
        [MaxLength(200)] public string? EntityId      { get; set; }
        public string? EventDataJson                  { get; set; }
        [MaxLength(50)]  public string Severity       { get; set; } = "Info";
        [MaxLength(50)]  public string? IpAddress     { get; set; }
        public DateTime OccurredAt                    { get; set; } = DateTime.UtcNow;
        public bool IsSecurityEvent                   { get; set; } = false;
    }
}
