using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EyeCareEHR.Infrastructure.Data;

namespace EyeCareEHR.Web.Controllers
{
    /// <summary>
    /// FHIR R4 read API. Builds FHIR-shaped JSON resources on the fly from EF Core entities.
    /// Base path: /fhir/r4
    /// Auth: requires AllStaff policy (same as other clinical endpoints). External
    /// systems should use a scoped API key / OAuth client — see IntegrationEndpoint.
    /// </summary>
    [Route("fhir/r4")]
    [Authorize(Policy = "AllStaff")]
    [Produces("application/fhir+json")]
    public class FhirController : Controller
    {
        private readonly EyeCareDbContext _db;
        public FhirController(EyeCareDbContext db) { _db = db; }

        // ── GET /fhir/r4/Patient/{id} ───────────────────────────────────────
        [HttpGet("Patient/{id:guid}")]
        public async Task<IActionResult> GetPatient(Guid id)
        {
            var p = await _db.Patients.FindAsync(id);
            if (p == null) return NotFound(OperationOutcome("not-found", "Patient not found"));

            var resource = new Dictionary<string, object?>
            {
                ["resourceType"] = "Patient",
                ["id"]           = p.Id.ToString(),
                ["identifier"]   = new[] {
                    new Dictionary<string, object?> {
                        ["system"] = "https://visioncareehr.com/mrn",
                        ["value"]  = p.MRN
                    }
                },
                ["active"] = p.IsActive,
                ["name"]   = new[] {
                    new Dictionary<string, object?> {
                        ["use"]    = "official",
                        ["family"] = p.LastName,
                        ["given"]  = new[] { p.FirstName, p.MiddleName }.Where(x => !string.IsNullOrEmpty(x))
                    }
                },
                ["gender"]    = (p.Gender ?? "unknown").ToLower(),
                ["birthDate"] = p.DateOfBirth.ToString("yyyy-MM-dd"),
                ["telecom"]   = new[] {
                    new Dictionary<string, object?> { ["system"]="phone", ["value"]=p.Phone, ["use"]="home" },
                    new Dictionary<string, object?> { ["system"]="email", ["value"]=p.Email, ["use"]="home" }
                },
                ["address"] = new[] {
                    new Dictionary<string, object?> {
                        ["line"]       = new[] { p.Address1 },
                        ["city"]       = p.City,
                        ["state"]      = p.State,
                        ["postalCode"] = p.ZipCode,
                        ["country"]    = "US"
                    }
                }
            };
            return Json(resource);
        }

        // ── GET /fhir/r4/Condition?patient={id} ─────────────────────────────
        [HttpGet("Condition")]
        public async Task<IActionResult> GetConditions([FromQuery] Guid patient)
        {
            var dx = await _db.PatientDiagnoses
                .Where(d => d.PatientId == patient)
                .OrderByDescending(d => d.OnsetDate)
                .ToListAsync();

            var entries = dx.Select(d => new Dictionary<string, object?>
            {
                ["resource"] = new Dictionary<string, object?>
                {
                    ["resourceType"] = "Condition",
                    ["id"]           = d.Id.ToString(),
                    ["subject"]      = new Dictionary<string, object?> { ["reference"] = $"Patient/{patient}" },
                    ["code"] = new Dictionary<string, object?>
                    {
                        ["coding"] = new[] {
                            new Dictionary<string, object?> {
                                ["system"]  = "http://hl7.org/fhir/sid/icd-10-cm",
                                ["code"]    = d.ICD10Code,
                                ["display"] = d.Description
                            }
                        },
                        ["text"] = d.Description
                    },
                    ["clinicalStatus"] = new Dictionary<string, object?>
                    {
                        ["coding"] = new[] {
                            new Dictionary<string, object?> {
                                ["system"] = "http://terminology.hl7.org/CodeSystem/condition-clinical",
                                ["code"]   = (d.Status ?? "active").ToLower()
                            }
                        }
                    },
                    ["onsetDateTime"] = d.OnsetDate?.ToString("yyyy-MM-dd"),
                    ["abatementDateTime"] = d.ResolvedDate?.ToString("yyyy-MM-dd")
                }
            }).ToList();

            return Json(Bundle(entries, dx.Count));
        }

        // ── GET /fhir/r4/MedicationRequest?patient={id} ─────────────────────
        [HttpGet("MedicationRequest")]
        public async Task<IActionResult> GetMedicationRequests([FromQuery] Guid patient)
        {
            var rx = await _db.Prescriptions
                .Where(r => r.PatientId == patient)
                .OrderByDescending(r => r.PrescribedDate)
                .ToListAsync();

            var entries = rx.Select(r => new Dictionary<string, object?>
            {
                ["resource"] = new Dictionary<string, object?>
                {
                    ["resourceType"] = "MedicationRequest",
                    ["id"]           = r.Id.ToString(),
                    ["status"]       = r.Status switch {
                                            "Active"    => "active",
                                            "Cancelled" => "cancelled",
                                            "Pending"   => "draft",
                                            _           => "completed"
                                        },
                    ["intent"]   = "order",
                    ["subject"]  = new Dictionary<string, object?> { ["reference"] = $"Patient/{patient}" },
                    ["medicationCodeableConcept"] = new Dictionary<string, object?>
                    {
                        ["text"] = r.DrugName,
                        ["coding"] = string.IsNullOrEmpty(r.NDCCode) ? null : new[] {
                            new Dictionary<string, object?> {
                                ["system"] = "http://hl7.org/fhir/sid/ndc",
                                ["code"]   = r.NDCCode
                            }
                        }
                    },
                    ["authoredOn"] = r.PrescribedDate.ToString("yyyy-MM-dd"),
                    ["dosageInstruction"] = new[] {
                        new Dictionary<string, object?> {
                            ["text"] = r.Directions,
                            ["route"] = r.IsOphthalmicDrop
                                ? new Dictionary<string, object?> { ["text"] = "Ophthalmic" }
                                : null
                        }
                    },
                    ["dispenseRequest"] = new Dictionary<string, object?>
                    {
                        ["quantity"] = new Dictionary<string, object?> { ["value"] = r.Quantity, ["unit"] = r.QuantityUnit },
                        ["numberOfRepeatsAllowed"] = r.Refills
                    }
                }
            }).ToList();

            return Json(Bundle(entries, rx.Count));
        }

        // ── GET /fhir/r4/Observation?patient={id} ───────────────────────────
        [HttpGet("Observation")]
        public async Task<IActionResult> GetObservations([FromQuery] Guid patient)
        {
            // Clinical notes carry vitals (IOP, VA) as observations
            var notes = await _db.ClinicalNotes
                .Where(n => n.PatientId == patient && (n.IOPRightEye != null || n.IOPLeftEye != null))
                .OrderByDescending(n => n.EncounterDate)
                .Take(20)
                .ToListAsync();

            var entries = new List<Dictionary<string, object?>>();
            foreach (var n in notes)
            {
                if (n.IOPRightEye.HasValue)
                    entries.Add(ObservationEntry(n.Id, "OD", patient, "IOP (Intraocular Pressure) - Right Eye", "8338-7", n.IOPRightEye.Value, "mm[Hg]", n.EncounterDate));
                if (n.IOPLeftEye.HasValue)
                    entries.Add(ObservationEntry(n.Id, "OS", patient, "IOP (Intraocular Pressure) - Left Eye", "8338-7", n.IOPLeftEye.Value, "mm[Hg]", n.EncounterDate));
            }

            // Diagnostic results as observations
            var diag = await _db.DiagnosticResults
                .Where(d => d.PatientId == patient && d.MeasurementValue1 != null)
                .OrderByDescending(d => d.PerformedAt)
                .Take(20)
                .ToListAsync();

            foreach (var d in diag)
            {
                entries.Add(new Dictionary<string, object?>
                {
                    ["resource"] = new Dictionary<string, object?>
                    {
                        ["resourceType"] = "Observation",
                        ["id"]           = d.Id.ToString(),
                        ["status"]       = "final",
                        ["code"] = new Dictionary<string, object?> { ["text"] = d.TestName },
                        ["subject"]            = new Dictionary<string, object?> { ["reference"] = $"Patient/{patient}" },
                        ["effectiveDateTime"]  = d.PerformedAt.ToString("yyyy-MM-dd'T'HH:mm:ssZ"),
                        ["valueQuantity"] = new Dictionary<string, object?>
                        {
                            ["value"] = d.MeasurementValue1,
                            ["unit"]  = d.MeasurementUnit
                        },
                        ["interpretation"] = string.IsNullOrEmpty(d.NormalAbnormal) ? null : new[] {
                            new Dictionary<string, object?> { ["text"] = d.NormalAbnormal }
                        }
                    }
                });
            }

            return Json(Bundle(entries, entries.Count));
        }

        private static Dictionary<string, object?> ObservationEntry(Guid id, string eye, Guid patientId, string display, string loincCode, decimal value, string unit, DateTime date) =>
            new()
            {
                ["resource"] = new Dictionary<string, object?>
                {
                    ["resourceType"] = "Observation",
                    ["id"]           = $"{id}-{eye}",
                    ["status"]       = "final",
                    ["code"] = new Dictionary<string, object?>
                    {
                        ["coding"] = new[] {
                            new Dictionary<string, object?> { ["system"]="http://loinc.org", ["code"]=loincCode, ["display"]=display }
                        },
                        ["text"] = display
                    },
                    ["bodySite"] = new Dictionary<string, object?> { ["text"] = eye == "OD" ? "Right eye structure" : "Left eye structure" },
                    ["subject"]           = new Dictionary<string, object?> { ["reference"] = $"Patient/{patientId}" },
                    ["effectiveDateTime"] = date.ToString("yyyy-MM-dd'T'HH:mm:ssZ"),
                    ["valueQuantity"] = new Dictionary<string, object?> { ["value"] = value, ["unit"] = unit, ["system"]="http://unitsofmeasure.org" }
                }
            };

        // ── GET /fhir/r4/DiagnosticReport?patient={id} ──────────────────────
        [HttpGet("DiagnosticReport")]
        public async Task<IActionResult> GetDiagnosticReports([FromQuery] Guid patient)
        {
            var diag = await _db.DiagnosticResults
                .Where(d => d.PatientId == patient)
                .OrderByDescending(d => d.PerformedAt)
                .Take(30)
                .ToListAsync();

            var entries = diag.Select(d => new Dictionary<string, object?>
            {
                ["resource"] = new Dictionary<string, object?>
                {
                    ["resourceType"] = "DiagnosticReport",
                    ["id"]           = d.Id.ToString(),
                    ["status"]       = d.IsReviewed ? "final" : "preliminary",
                    ["code"]         = new Dictionary<string, object?> { ["text"] = d.TestName },
                    ["subject"]      = new Dictionary<string, object?> { ["reference"] = $"Patient/{patient}" },
                    ["effectiveDateTime"] = d.PerformedAt.ToString("yyyy-MM-dd'T'HH:mm:ssZ"),
                    ["issued"]       = (d.ReviewedAt ?? d.PerformedAt).ToString("yyyy-MM-dd'T'HH:mm:ssZ"),
                    ["category"] = new[] {
                        new Dictionary<string, object?> { ["text"] = d.EquipmentType }
                    },
                    ["conclusion"] = d.Interpretation,
                    ["conclusionCode"] = string.IsNullOrEmpty(d.NormalAbnormal) ? null : new[] {
                        new Dictionary<string, object?> { ["text"] = d.NormalAbnormal }
                    }
                }
            }).ToList();

            return Json(Bundle(entries, diag.Count));
        }

        // ── Helpers ──────────────────────────────────────────────────────
        private static Dictionary<string, object?> Bundle(List<Dictionary<string, object?>> entries, int total) => new()
        {
            ["resourceType"] = "Bundle",
            ["type"]         = "searchset",
            ["total"]        = total,
            ["entry"]        = entries
        };

        private static Dictionary<string, object?> OperationOutcome(string code, string diagnostics) => new()
        {
            ["resourceType"] = "OperationOutcome",
            ["issue"] = new[] {
                new Dictionary<string, object?> {
                    ["severity"]    = "error",
                    ["code"]        = code,
                    ["diagnostics"] = diagnostics
                }
            }
        };
    }
}
