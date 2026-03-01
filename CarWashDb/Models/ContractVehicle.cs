using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CarWashManagement.Models
{
    [Table("ContractVehicles")]
    public class ContractVehicle
    {
        [Key]
        public int ContractVehicleID { get; set; }

        [Required]
        public int ContractID { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "License Plate")]
        public string NumberPlate { get; set; }

        [StringLength(50)]
        public string Make { get; set; }

        [StringLength(50)]
        public string Model { get; set; }

        public DateTime AddedDate { get; set; } = DateTime.Now;

        [ForeignKey("ContractID")]
        public virtual Contract Contract { get; set; }
    }
}
