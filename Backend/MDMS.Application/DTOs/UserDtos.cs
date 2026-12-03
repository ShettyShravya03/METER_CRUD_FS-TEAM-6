using System.ComponentModel.DataAnnotations;

namespace MDMS.Application.DTOs;

// Define the required details and validation rules for a customer.
public record CustomerRequest(
    [Required, MaxLength(100)]
    string Name,

    [Required, EmailAddress, MaxLength(254)]
    string Email,

    [Required, Phone, MaxLength(20)]
    string Phone
);