namespace cw8.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using cw8.Models; 
using cw8.DTOs;

[ApiController]
[Route("api/[controller]")]
public class PatientsController : ControllerBase
{
    private readonly HospitalDbContext _context;
    
    public PatientsController(HospitalDbContext context)
    {
        _context = context;
    }

    // Zad 2: GET /api/patients
    [HttpGet]
    public async Task<IActionResult> GetPatients([FromQuery] string? search)
    {
        var query = _context.Patients
            .Include(p => p.Admissions)
                .ThenInclude(a => a.Ward)
            .Include(p => p.BedAssignments)
                .ThenInclude(ba => ba.Bed)
                    .ThenInclude(b => b.BedType)
            .Include(p => p.BedAssignments)
                .ThenInclude(ba => ba.Bed)
                    .ThenInclude(b => b.Room)
                        .ThenInclude(r => r.Ward)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p => 
                EF.Functions.Like(p.FirstName, $"%{search}%") || 
                EF.Functions.Like(p.LastName, $"%{search}%"));
        }

        var patients = await query.Select(p => new PatientDto
        {
            Pesel = p.Pesel,
            FirstName = p.FirstName,
            LastName = p.LastName,
            Age = p.Age,
            Sex = p.Sex ? "Male" : "Female", 
            Admissions = p.Admissions.Select(a => new AdmissionDto
            {
                Id = a.Id,
                AdmissionDate = a.AdmissionDate,
                DischargeDate = a.DischargeDate,
                Ward = new WardDto { Id = a.Ward.Id, Name = a.Ward.Name, Description = a.Ward.Description }
            }).ToList(),
            BedAssignments = p.BedAssignments.Select(ba => new BedAssignmentDto
            {
                Id = ba.Id,
                From = ba.From,
                To = ba.To,
                Bed = new BedDto
                {
                    Id = ba.Bed.Id,
                    BedType = new BedTypeDto { Id = ba.Bed.BedType.Id, Name = ba.Bed.BedType.Name, Description = ba.Bed.BedType.Description },
                    Room = new RoomDto
                    {
                        Id = ba.Bed.Room.Id,
                        HasTv = ba.Bed.Room.HasTv,
                        Ward = new WardDto { Id = ba.Bed.Room.Ward.Id, Name = ba.Bed.Room.Ward.Name, Description = ba.Bed.Room.Ward.Description }
                    }
                }
            }).ToList()
        }).ToListAsync();

        return Ok(patients);
    }

    // Zad 3: POST /api/patients/{id}/bedassignments
    [HttpPost("{id}/bedassignments")]
    public async Task<IActionResult> AssignBed(string id, [FromBody] AssignBedRequestDto request)
    {
        var patientExists = await _context.Patients.AnyAsync(p => p.Pesel == id);
        if (!patientExists)
        {
            return NotFound($"Patient with PESEL '{id}' was not found in the system.");
        }

        var availableBed = await _context.Beds
            .Where(b => b.BedType.Name == request.BedType && b.Room.Ward.Name == request.Ward)
            .Where(b => !b.BedAssignments.Any(existing => 
                (request.To == null || existing.From < request.To) &&
                (existing.To == null || existing.To > request.From)
            ))
            .FirstOrDefaultAsync();

        if (availableBed == null)
        {
            return NotFound($"No available bed of type '{request.BedType}' found in ward '{request.Ward}' for the specified timeframe.");
        }

        var assignment = new BedAssignment
        {
            PatientPesel = id,
            BedId = availableBed.Id,
            From = request.From,
            To = request.To
        };

        _context.BedAssignments.Add(assignment);
        await _context.SaveChangesAsync();

        return StatusCode(201, new { Message = "Bed successfully assigned." });
    }
}