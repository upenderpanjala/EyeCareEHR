using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using EyeCareEHR.Core.Entities;

namespace EyeCareEHR.Infrastructure.Data.Seed
{
    public static class DatabaseSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var sp     = scope.ServiceProvider;
            var db     = sp.GetRequiredService<EyeCareDbContext>();
            var um     = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var rm     = sp.GetRequiredService<RoleManager<IdentityRole>>();
            var logger = sp.GetRequiredService<ILogger<DatabaseSeederMarker>>();

            logger.LogInformation("Starting database seed…");
            // Tables already created by Program.cs startup
            await SeedRolesAsync(rm);
            var practiceId = await SeedPracticeAsync(db);
            await SeedUsersAsync(um, practiceId);
            await SeedInsurancePlansAsync(db, practiceId);
            await SeedExamTemplatesAsync(db, practiceId);
            await SeedSamplePatientsAsync(db, practiceId);

            logger.LogInformation("Database seeding complete.");
        }

        // ── Roles ──────────────────────────────────────────────────────────────
        private static async Task SeedRolesAsync(RoleManager<IdentityRole> rm)
        {
            var roles = new[]
            {
                "SuperAdmin","PracticeAdmin","Ophthalmologist","Optometrist",
                "RetinaSpecialist","PediatricSpecialist","Technician",
                "FrontDesk","BillingStaff","PatientPortal"
            };
            foreach (var r in roles)
                if (!await rm.RoleExistsAsync(r))
                    await rm.CreateAsync(new IdentityRole(r));
        }

        // ── Practice ───────────────────────────────────────────────────────────
        private static async Task<Guid> SeedPracticeAsync(EyeCareDbContext db)
        {
            var id = Guid.Parse("10000000-0000-0000-0000-000000000001");
            if (db.Practices.Any()) return id;

            db.Practices.Add(new Practice
            {
                Id           = id,
                Name         = "VisionCare Ophthalmology Group",
                LegalName    = "VisionCare Eye Care Associates, LLC",
                TaxId        = "12-3456789",
                NPI          = "1234567890",
                Phone        = "(555) 800-2020",
                Fax          = "(555) 800-2021",
                Email        = "info@visioncareehr.com",
                Website      = "https://www.visioncareehr.com",
                PracticeType = "Group",
                Specialty    = "Ophthalmology",
                IsActive     = true,
                IsMultiLocation = true,
                SubscriptionPlan   = "Enterprise",
                SubscriptionExpiry = DateTime.UtcNow.AddYears(1),
                MaxUsers     = 50,
                BrandingJson = "{\"primaryColor\":\"#004B8E\",\"accentColor\":\"#F68026\"}",
                SettingsJson = "{\"aiEnabled\":true,\"retinaModule\":true,\"pediatricModule\":true}"
            });

            db.PracticeLocations.AddRange(
                new PracticeLocation
                {
                    Id = Guid.Parse("20000000-0000-0000-0000-000000000001"),
                    PracticeId = id, Name = "Main Campus",
                    Address1 = "123 Eye Care Blvd", City = "Chicago", State = "IL", ZipCode = "60601",
                    Phone = "(555) 800-2020", NPI = "1234567891",
                    IsMainLocation = true, IsActive = true
                },
                new PracticeLocation
                {
                    Id = Guid.Parse("20000000-0000-0000-0000-000000000002"),
                    PracticeId = id, Name = "North Shore Clinic",
                    Address1 = "456 Lakeview Drive", City = "Evanston", State = "IL", ZipCode = "60201",
                    Phone = "(555) 800-2030", NPI = "1234567892",
                    IsMainLocation = false, IsActive = true
                }
            );

            await db.SaveChangesAsync();
            return id;
        }

        // ── Users ──────────────────────────────────────────────────────────────
        private static async Task SeedUsersAsync(UserManager<ApplicationUser> um, Guid practiceId)
        {
            var users = new[]
            {
                (Email:"admin@visioncareehr.com",        First:"System",   Last:"Administrator", Role:"SuperAdmin",          Title:"",    Creds:"",    NPI:""),
                (Email:"dr.johnson@visioncareehr.com",   First:"Michael",  Last:"Johnson",       Role:"Ophthalmologist",     Title:"Dr.", Creds:"MD",  NPI:"9876543210"),
                (Email:"dr.chen@visioncareehr.com",      First:"Sarah",    Last:"Chen",          Role:"RetinaSpecialist",    Title:"Dr.", Creds:"MD",  NPI:"9876543211"),
                (Email:"dr.patel@visioncareehr.com",     First:"Priya",    Last:"Patel",         Role:"PediatricSpecialist", Title:"Dr.", Creds:"OD",  NPI:"9876543212"),
                (Email:"dr.kim@visioncareehr.com",       First:"James",    Last:"Kim",           Role:"Optometrist",         Title:"Dr.", Creds:"OD",  NPI:"9876543213"),
                (Email:"tech@visioncareehr.com",         First:"Lisa",     Last:"Torres",        Role:"Technician",          Title:"",    Creds:"COT", NPI:""),
                (Email:"frontdesk@visioncareehr.com",    First:"Mark",     Last:"Williams",      Role:"FrontDesk",           Title:"",    Creds:"",    NPI:""),
                (Email:"billing@visioncareehr.com",      First:"Jennifer", Last:"Smith",         Role:"BillingStaff",        Title:"",    Creds:"CPC", NPI:""),
            };

            foreach (var u in users)
            {
                if (await um.FindByEmailAsync(u.Email) != null) continue;
                var user = new ApplicationUser
                {
                    UserName       = u.Email,
                    Email          = u.Email,
                    EmailConfirmed = true,
                    FirstName      = u.First,
                    LastName       = u.Last,
                    Title          = string.IsNullOrEmpty(u.Title) ? null : u.Title,
                    Credentials    = string.IsNullOrEmpty(u.Creds) ? null : u.Creds,
                    NPI            = string.IsNullOrEmpty(u.NPI) ? null : u.NPI,
                    PracticeId     = practiceId,
                    Role           = u.Role,
                    IsActive       = true,
                    MFAEnabled     = false
                };
                var result = await um.CreateAsync(user, "EyeCare@2024!");
                if (result.Succeeded)
                    await um.AddToRoleAsync(user, u.Role);
            }
        }

        // ── Insurance Plans ────────────────────────────────────────────────────
        private static async Task SeedInsurancePlansAsync(EyeCareDbContext db, Guid practiceId)
        {
            if (db.InsurancePlans.Any()) return;
            db.InsurancePlans.AddRange(
                new InsurancePlan { PracticeId=practiceId, PayerName="BlueCross BlueShield",    PlanName="BCBS PPO",             PayerId="00060", InsuranceType="Commercial", DefaultCopay=25m,  AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="UnitedHealthcare",         PlanName="UHC Choice Plus",      PayerId="87726", InsuranceType="Commercial", DefaultCopay=30m,  AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="Aetna",                    PlanName="Aetna Choice POS",     PayerId="60054", InsuranceType="Commercial", DefaultCopay=25m,  AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="Medicare",                 PlanName="Medicare Part B",      PayerId="01112", InsuranceType="Medicare",   DefaultCopay=0m,   RequiresPriorAuth=true, AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="Medicaid",                 PlanName="Medicaid FFS",         PayerId="77777", InsuranceType="Medicaid",   DefaultCopay=0m,   AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="Cigna",                    PlanName="Cigna Open Access",    PayerId="62308", InsuranceType="Commercial", DefaultCopay=30m,  AcceptsElectronicClaims=true },
                new InsurancePlan { PracticeId=practiceId, PayerName="Humana",                   PlanName="Humana Choice PPO",    PayerId="61101", InsuranceType="Commercial", DefaultCopay=25m,  AcceptsElectronicClaims=true }
            );
            await db.SaveChangesAsync();
        }

        // ── Exam Templates ─────────────────────────────────────────────────────
        private static async Task SeedExamTemplatesAsync(EyeCareDbContext db, Guid practiceId)
        {
            if (db.ExamTemplates.Any()) return;
            db.ExamTemplates.AddRange(
                new ExamTemplate { PracticeId=practiceId, Name="Comprehensive Eye Exam", TemplateType="Comprehensive", IsDefault=true,  IsActive=true, SortOrder=1,
                    TemplateJson="{\"sections\":[\"ChiefComplaint\",\"HPI\",\"VisualAcuity\",\"Refraction\",\"IOP\",\"SlitLamp\",\"FundusExam\",\"Assessment\",\"Plan\",\"Billing\"]}" },
                new ExamTemplate { PracticeId=practiceId, Name="Pediatric Eye Exam",      TemplateType="Pediatric",     IsDefault=false, IsActive=true, SortOrder=2,
                    TemplateJson="{\"sections\":[\"ChiefComplaint\",\"DevelopmentalHistory\",\"VisualAcuity\",\"Strabismus\",\"Amblyopia\",\"CycloplegicRefraction\",\"SlitLamp\",\"Assessment\",\"SchoolForms\"]}" },
                new ExamTemplate { PracticeId=practiceId, Name="Retina Exam",             TemplateType="Retina",        IsDefault=false, IsActive=true, SortOrder=3,
                    TemplateJson="{\"sections\":[\"ChiefComplaint\",\"InjectionHistory\",\"OCT\",\"FundusPhoto\",\"VisualAcuity\",\"IOP\",\"DilatedExam\",\"AMD\",\"DiabeticRetinopathy\",\"Injection\",\"Assessment\"]}" },
                new ExamTemplate { PracticeId=practiceId, Name="Glaucoma Follow-Up",     TemplateType="Glaucoma",      IsDefault=false, IsActive=true, SortOrder=4,
                    TemplateJson="{\"sections\":[\"Medications\",\"IOP\",\"VisualFields\",\"OCT_RNFL\",\"DilatedExam\",\"TargetIOP\",\"Assessment\",\"Plan\"]}" }
            );
            await db.SaveChangesAsync();
        }

        // ── Sample Patients ────────────────────────────────────────────────────
        private static async Task SeedSamplePatientsAsync(EyeCareDbContext db, Guid practiceId)
        {
            if (db.Patients.Any()) return;
            db.Patients.AddRange(
                new Patient { MRN="VC-000001", FirstName="Robert",  LastName="Anderson", DateOfBirth=new DateTime(1958,3,15),  Gender="Male",   Phone="(312)555-1001", Email="r.anderson@email.com", Address1="789 Oak St",     City="Chicago",  State="IL", ZipCode="60614", PracticeId=practiceId, IsMacularDegenerationPatient=true, IsRetinaPatient=true,   HipaaConsentSigned=true, HipaaConsentDate=DateTime.UtcNow.AddDays(-30) },
                new Patient { MRN="VC-000002", FirstName="Maria",   LastName="Garcia",   DateOfBirth=new DateTime(1945,7,22),  Gender="Female", Phone="(312)555-1002", Email="m.garcia@email.com",   Address1="234 Maple Ave",  City="Chicago",  State="IL", ZipCode="60657", PracticeId=practiceId, IsDiabeticPatient=true,             IsRetinaPatient=true,   HipaaConsentSigned=true, HipaaConsentDate=DateTime.UtcNow.AddDays(-60) },
                new Patient { MRN="VC-000003", FirstName="Emily",   LastName="Thompson", DateOfBirth=new DateTime(2018,11,8),  Gender="Female", Phone="(847)555-1003", Email="e.parent@email.com",   Address1="567 Elm Drive",  City="Evanston", State="IL", ZipCode="60201", PracticeId=practiceId, IsPediatricPatient=true,                                     HipaaConsentSigned=true, HipaaConsentDate=DateTime.UtcNow.AddDays(-45) },
                new Patient { MRN="VC-000004", FirstName="James",   LastName="Wilson",   DateOfBirth=new DateTime(1962,5,30),  Gender="Male",   Phone="(312)555-1004", Email="j.wilson@email.com",   Address1="890 Pine Street", City="Chicago", State="IL", ZipCode="60611", PracticeId=practiceId, IsGlaucomaPatient=true,                                      HipaaConsentSigned=true, HipaaConsentDate=DateTime.UtcNow.AddDays(-15) }
            );
            await db.SaveChangesAsync();
        }
    }

    // Internal marker for the logger generic
    internal class DatabaseSeederMarker { }
}
