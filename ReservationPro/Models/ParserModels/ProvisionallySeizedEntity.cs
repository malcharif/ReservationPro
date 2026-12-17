using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace ReservationPro.Models
{
    public class ProvisionallySeizedEntity
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? ProvisionallySeizedEntityId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same decision even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? ProvisionallySeizedEntityOriginalId { get; set; }

        // - - - RequestedSide - - -
        [JsonPropertyName("requestedSide")]
        [Display(Name = "الجهة الطالبة للقرار")]
        public virtual RequestedSide RequestedSide { get; set; }

        // - - - Archive - - -
        [JsonPropertyName("archive")]
        public virtual Archive Archive { get; set; }

        // - - - DecisionType - - -
        [JsonPropertyName("decisionType")]
        [Display(Name = "نوع القرار")]
        public virtual DecisionType DecisionType { get; set; }

        // - - - DecisionStatus - - -
        /*
        /// <summary>
        /// Object/s of #Uknown value #?
        /// </summary>
        [JsonPropertyName("decisionStatus")]
        public virtual DecisionStatus DecisionStatus { get; set; }
        */

        // - - - IssuerSide - - -
        [JsonPropertyName("issuerside")]
        [Display(Name = "الجهة المصدرة للقرار")]
        public virtual IssuerSide IssuerSide { get; set; }

        // - - - MarkType - - -
        [JsonPropertyName("markType")]
        [Display(Name = "نوع الإشارة")]
        public virtual MarkType MarkType { get; set; }

        // - - - Number - - -
        [JsonPropertyName("number")]
        [Display(Name = "رقم القرار")]
        public string Number { get; set; }

        // - - - Date - - -
        [JsonPropertyName("date")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        [Display(Name = "تاريخ القرار")]
        public DateTimeOffset? Date { get; set; }

        // - - - CancelDate - - -
        [JsonPropertyName("cancelDate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? CancelDate { get; set; }

        // - - - IsCompleted - - -
        [JsonPropertyName("isCompleted")]
        public bool? IsCompleted { get; set; }

        // - - - IsDone - - -
        [JsonPropertyName("isDone")]
        public bool? IsDone { get; set; }

        // - - - FolderNumber - - -
        [JsonPropertyName("folderNo")]
        public string FolderNumber { get; set; }

        // - - - IsRelatedDecision - - -
        [JsonPropertyName("isRelatedDecision")]
        [Display(Name = "واقعة؟")]
        public bool? IsRelatedDecision { get; set; }

        // - - - BasicDecisionNumber - - -
        [JsonPropertyName("basicDecisionNumber")]
        [Display(Name = "رقم القرار الأساسي")]
        public string BasicDecisionNumber { get; set; }

        // - - - BasicDecisionDate - - -
        [JsonPropertyName("basicDecisionDate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? BasicDecisionDate { get; set; }

        // - - - DesisionRequesterDetails - - -
        [JsonPropertyName("desisionSequesterDetails")]
        public virtual ICollection<DesisionSequesterDetailsElement> DesisionRequesterDetails { get; set; }

        // - - - CautionRequesterDecisionRelatedForRelatedDecision - - -
        /*
        /// <summary>
        /// Object/s of #Uknown value #?
        /// </summary>
        [JsonPropertyName("cautionSequesterDecisionRelatedsForRelatedDecition")]
        public virtual ICollection<CautionRequesterDecisionRelatedForRelatedDecisionElement> CautionRequesterDecisionRelatedForRelatedDecision { get; set; }
        */

        // - - - CautionRequesterDecisionRelatedForCautionRequesterDecision - - -
        [JsonPropertyName("cautionSequesterDecisionRelatedsForCautionSequesterDecision")]
        public virtual ICollection<CautionRequesterDecisionRelatedForCautionRequesterDecisionElement> CautionRequesterDecisionRelatedForCautionRequesterDecision { get; set; }

        // - - - InsertDate - - -
        [JsonPropertyName("insertDate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        [Display(Name = "تاريخ الإدخال")]
        public DateTimeOffset? InsertDate { get; set; }

        // - - - ParentId - - -
        [JsonPropertyName("parentId")]
        public int? ParentId { get; set; }

        // - - - Normalized search column (filled by Search.SearchIndexer) - - -
        [JsonIgnore, MaxLength(400)]
        public string SearchNumbers { get; set; }
        [JsonIgnore]
        public byte? SearchIndexVersion { get; set; }
    }
}