// EdiWeave.Next - LGPL-3.0, see LICENSE in the repository root.
// All data below is synthetic. Never put real patient data in tests.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using EdiWeave.Core.Model.Edi;
using EdiWeave.Core.Model.Edi.ErrorContexts;
using EdiWeave.Framework.Readers;
using EdiWeave.Healthcare;
using EdiWeave.Hipaa835;
using EdiWeave.Rules.HIPAA_005010X222A1_837;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EdiWeave.UnitTests.Healthcare
{
    /// <summary>The optional parts of the 837P writer: other countries, provider loops, accidents, grouping and claim-level errors.</summary>
    [TestClass]
    public class Claim837POptionsTests
    {
        private static readonly DateTime Today = new DateTime(2026, 11, 17);

        /// <summary>Written by version 9.1.0 for <see cref="DefaultBatch"/>, with line breaks added here only for reading.</summary>
        private const string Version910Output =
            "ISA*00*          *00*          *ZZ*SYNCLINIC      *ZZ*SYNHOUSE       *261117*1030*^*00501*000000001*0*T*:~" +
            "GS*HC*SYNCLINIC*SYNHOUSE*20261117*1030*1*X*005010X222A1~" +
            "ST*837*0001*005010X222A1~" +
            "BHT*0019*00*1*20261117*1030*CH~" +
            "NM1*41*2*SYNTHETIC CLINIC*****46*SYNCLINIC~" +
            "PER*IC*BILLING OFFICE*TE*2125550100~" +
            "NM1*40*2*SYNTHETIC CLEARINGHOUSE*****46*SYNHOUSE~" +
            "HL*1**20*1~" +
            "PRV*BI*PXC*207Q00000X~" +
            "NM1*85*2*SYNTHETIC CLINIC*****XX*1234567893~" +
            "N3*2 SAMPLE LANE~" +
            "N4*SAMPLEVILLE*NY*12345~" +
            "REF*EI*123456789~" +
            "HL*2*1*22*1~" +
            "SBR*P*18*GRP100******CI~" +
            "NM1*IL*1*TESTPATIENT*ALPHA****MI*SYN0001~" +
            "N3*1 EXAMPLE STREET~" +
            "N4*EXAMPLEVILLE*NY*123456789~" +
            "DMG*D8*19800517*F~" +
            "NM1*PR*2*SYNTHETIC HEALTH INSURER*****PI*PAYER01~" +
            "CLM*CLAIM-001*200***11:B:1*Y*A*Y*Y~" +
            "HI*ABK:J069*ABF:R5081~" +
            "LX*1~" +
            "SV1*HC:99214:25*120*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-001-1~" +
            "LX*2~" +
            "SV1*HC:93000*80*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-001-2~" +
            "CLM*CLAIM-002*200***11:B:7*Y*A*Y*Y~" +
            "REF*F8*ORIG0001~" +
            "REF*G1*AUTH0001~" +
            "HI*ABK:J069*ABF:R5081~" +
            "NM1*82*1*TESTDOCTOR*GAMMA****XX*1245319599~" +
            "PRV*PE*PXC*207R00000X~" +
            "LX*1~" +
            "SV1*HC:99214:25*120*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-002-1~" +
            "LX*2~" +
            "SV1*HC:93000*80*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-002-2~" +
            "HL*3*2*23*0~" +
            "PAT*19~" +
            "NM1*QC*1*TESTPATIENT*KID*Q~" +
            "N3*1 EXAMPLE STREET*UNIT 2~" +
            "N4*EXAMPLEVILLE*NY*123456789*US~" +
            "DMG*D8*20150202*M~" +
            "CLM*CLAIM-003*200***11:B:1*Y*A*Y*Y~" +
            "HI*ABK:J069*ABF:R5081~" +
            "LX*1~" +
            "SV1*HC:99214:25*120*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-003-1~" +
            "LX*2~" +
            "SV1*HC:93000*80*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-003-2~" +
            "HL*4*1*22*0~" +
            "SBR*P*18*GRP100******CI~" +
            "NM1*IL*1*TESTPATIENT*BETA****MI*SYN0002~" +
            "N3*1 EXAMPLE STREET~" +
            "N4*EXAMPLEVILLE*NY*123456789~" +
            "DMG*D8*19800517*F~" +
            "NM1*PR*2*SYNTHETIC HEALTH INSURER*****PI*PAYER01~" +
            "CLM*CLAIM-004*200***11:B:1*Y*A*Y*Y~" +
            "HI*ABK:J069*ABF:R5081~" +
            "NM1*82*1*TESTDOCTOR*GAMMA****XX*1245319599~" +
            "LX*1~" +
            "SV1*HC:99214:25*120*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-004-1~" +
            "LX*2~" +
            "SV1*HC:93000*80*UN*1***1~" +
            "DTP*472*D8*20261103~" +
            "REF*6R*CLAIM-004-2~" +
            "SE*77*0001~" +
            "GE*1*1~" +
            "IEA*1*000000001~";

        private static Claim837PBatch DefaultBatch()
        {
            var batch = TestData.Batch();
            var replacement = TestData.Claim("CLAIM-002", "TESTPATIENT", "ALPHA", "SYN0001");
            replacement.FrequencyCode = "7";
            replacement.OriginalPayerClaimNumber = "ORIG0001";
            replacement.PriorAuthorization = "AUTH0001";
            replacement.Rendering = new RenderingProvider { LastName = "TESTDOCTOR", FirstName = "GAMMA", Npi = TestData.RenderingNpi, TaxonomyCode = "207R00000X" };
            var dependent = TestData.Claim("CLAIM-003", "TESTPATIENT", "ALPHA", "SYN0001");
            dependent.Patient = Kid("Q");
            var other = TestData.Claim("CLAIM-004", "TESTPATIENT", "BETA", "SYN0002");
            other.Rendering = new RenderingProvider { LastName = "TESTDOCTOR", FirstName = "GAMMA", Npi = TestData.RenderingNpi };
            batch.Claims.Add(replacement);
            batch.Claims.Add(dependent);
            batch.Claims.Add(other);
            return batch;
        }

        private static Dependent Kid(string middle) => new Dependent
        {
            LastName = "TESTPATIENT", FirstName = "KID", MiddleName = middle, DateOfBirth = new DateTime(2015, 2, 2), Gender = "M",
            Address = new Address { Line1 = "1 EXAMPLE STREET", Line2 = "UNIT 2", City = "EXAMPLEVILLE", State = "NY", PostalCode = "12345-6789", Country = "US" }
        };

        private static Address Foreign(string street) => new Address { Line1 = street, City = "EXAMPLETOWN", PostalCode = "AB 12", Country = "CA" };

        private static Claim837PBatch ForeignBatch()
        {
            var batch = TestData.Batch();
            batch.Validation = Claim837PValidationOptions.OutsideUnitedStates();
            batch.Billing.Address = Foreign("2 SAMPLE LANE");
            batch.Billing.Npi = "1234567890";
            batch.Claims[0].Subscriber.Address = Foreign("1 EXAMPLE STREET");
            return batch;
        }

        /// <summary>Writes the batch, reads it back with the rules engine and requires a structurally valid message.</summary>
        private static TS837 RoundTrip(Claim837PBatch batch, out string[] segments)
        {
            var x12 = Claim837PWriter.Write(batch, TestData.Options());
            segments = X12Tokenizer.Tokenize(x12, out _).Select(s => s.Raw).ToArray();
            List<EdiItem> items;
            using (var reader = new X12Reader(new MemoryStream(Encoding.UTF8.GetBytes(x12)), mc => Assembly.Load(new AssemblyName("EdiWeave.Rules.Hipaa005010"))))
                items = reader.ReadToEnd().ToList();
            Assert.IsNull(items.OfType<ReaderErrorContext>().FirstOrDefault()?.Exception?.Message);
            var message = items.OfType<TS837>().Single();
            message.IsValid(out var context);
            // The rules project ships a demo validator ("CustomValidationSegment") that flags every loop 2000A.
            var errors = context == null ? new List<string>() : context.Errors.Where(e => e.Name != "CustomValidationSegment").Select(e => e.Name + " " + e.Message).ToList();
            Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
            return message;
        }

        private static Loop_2300 FirstClaim(TS837 message) => message.Loop_2000A.Single().Loop_2000B[0].Loop_2300[0];

        private static string[] Codes(Claim837PBatch batch) => Claim837PValidator.Validate(batch, Today)
            .Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Code).ToArray();

        private static void AssertConsecutive(string[] segments, params string[] expected)
        {
            var start = Array.IndexOf(segments, expected[0]);
            Assert.IsTrue(start >= 0, "Missing " + expected[0]);
            CollectionAssert.AreEqual(expected, segments.Skip(start).Take(expected.Length).ToArray());
        }

        [TestMethod]
        public void DefaultsWriteTheSameBytesAsVersion910()
        {
            Assert.AreEqual(Version910Output, Claim837PWriter.Write(DefaultBatch(), TestData.Options()));
        }

        [TestMethod]
        public void ForeignPostalCodeIsWrittenAsGiven()
        {
            var message = RoundTrip(ForeignBatch(), out var segments);
            Assert.AreEqual(2, segments.Count(s => s == "N4*EXAMPLETOWN**AB 12*CA"));
            Assert.AreEqual("AB 12", message.Loop_2000A[0].Loop_2000B[0].All_NM1_3.Loop_2010BA.N4_SubscriberCity_State_ZIPCode.SubscriberPostalZoneorZIPCode_03);
        }

        [TestMethod]
        public void UnitedStatesPostalCodeKeepsOnlyDigits()
        {
            foreach (var country in new[] { null, "", "US", "us", "USA" })
            {
                var batch = TestData.Batch();
                batch.Billing.Address.PostalCode = "12345-6789";
                batch.Billing.Address.Country = country;
                StringAssert.Contains(Claim837PWriter.Write(batch, TestData.Options()), "N4*SAMPLEVILLE*NY*123456789");
            }
        }

        [TestMethod]
        public void UnitedStatesChecksAreOnByDefaultAndSwitchedOffOneByOne()
        {
            var batch = ForeignBatch();
            batch.Billing.Tin = "12";
            batch.Validation = new Claim837PValidationOptions();
            CollectionAssert.AreEquivalent(new[] { "NPI_INVALID", "TIN_INVALID", "ADDRESS_STATE", "ADDRESS_ZIP", "ADDRESS_STATE", "ADDRESS_ZIP" }, Codes(batch));

            batch.Validation.CheckNpi = false;
            CollectionAssert.DoesNotContain(Codes(batch), "NPI_INVALID");
            batch.Validation.CheckTaxId = false;
            CollectionAssert.DoesNotContain(Codes(batch), "TIN_INVALID");
            batch.Validation.CheckState = false;
            CollectionAssert.DoesNotContain(Codes(batch), "ADDRESS_STATE");
            batch.Validation.CheckZip = false;
            Assert.AreEqual(0, Codes(batch).Length);

            // Switched off means another format, not a missing value.
            batch.Billing.Npi = " ";
            batch.Billing.Tin = null;
            CollectionAssert.AreEquivalent(new[] { "IDENTIFIER_MISSING", "TIN_MISSING" }, Codes(batch));
        }

        [TestMethod]
        public void TaxIdLineCanBeLeftOutOrChanged()
        {
            var batch = TestData.Batch();
            batch.Billing.IncludeTaxId = false;
            batch.Billing.Tin = null;
            Assert.AreEqual(0, Codes(batch).Length);
            // Not read back with the rules engine: the guide requires this line, so the rules engine reports it as missing.
            var segments = X12Tokenizer.Tokenize(Claim837PWriter.Write(batch, TestData.Options()), out _).Select(s => s.Raw).ToArray();
            AssertConsecutive(segments, "N4*SAMPLEVILLE*NY*12345", "HL*2*1*22*0");

            batch.Billing.IncludeTaxId = true;
            batch.Billing.TaxIdQualifier = "24";
            batch.Billing.TaxIdValue = "SYN-A1";
            CollectionAssert.AreEqual(new[] { "TIN_INVALID" }, Codes(batch));
            batch.Billing.TaxIdValue = "123456789" + new string('-', 42);
            CollectionAssert.AreEqual(new[] { "IDENTIFIER_LENGTH" }, Codes(batch));
            batch.Billing.TaxIdValue = "SYN-A1";
            batch.Validation.CheckTaxId = false;
            segments = X12Tokenizer.Tokenize(Claim837PWriter.Write(batch, TestData.Options()), out _).Select(s => s.Raw).ToArray();
            AssertConsecutive(segments, "N4*SAMPLEVILLE*NY*12345", "REF*24*SYN-A1");

            batch.Billing.TaxIdQualifier = "SY";
            batch.Billing.TaxIdValue = null;
            batch.Billing.Tin = "12-3456789";
            var message = RoundTrip(batch, out _);
            var tax = message.Loop_2000A[0].All_NM1_2.Loop_2010AA.All_REF.REF_BillingProviderTaxIdentification;
            Assert.AreEqual("SY", tax.ReferenceIdentificationQualifier_01);
        }

        [TestMethod]
        public void ProviderLoopsAreWrittenInGuideOrder()
        {
            var batch = TestData.Batch();
            var claim = batch.Claims[0];
            claim.Referring = new ReferringProvider { LastName = "TESTREFERRER", FirstName = "DELTA", MiddleName = "R", Npi = TestData.RenderingNpi };
            claim.Referring.SecondaryIds.Add(new SecondaryIdentifier("0B", "SYNLIC1"));
            claim.Rendering = new RenderingProvider { LastName = "TESTDOCTOR", FirstName = "GAMMA", MiddleName = "M", Npi = TestData.RenderingNpi, TaxonomyCode = "207R00000X" };
            claim.Rendering.SecondaryIds.Add(new SecondaryIdentifier("G2", "SYNPROV1"));
            claim.Facility = new ServiceFacility { Name = "SYNTHETIC LAB", FreeTextId = "SYNTHETIC LAB", Address = Foreign("3 SPECIMEN ROAD") };
            claim.Facility.SecondaryIds.Add(new SecondaryIdentifier("LU", "SITE2"));
            batch.Validation.CheckState = batch.Validation.CheckZip = false;
            claim.ServiceLines[1].Ordering = new ReferringProvider { LastName = "TESTORDERER", FirstName = "EPSILON" };
            claim.ServiceLines[1].Ordering.SecondaryIds.Add(new SecondaryIdentifier("G2", "SYNPROV2"));

            var message = RoundTrip(batch, out var segments);

            AssertConsecutive(segments,
                "HI*ABK:J069*ABF:R5081",
                "NM1*DN*1*TESTREFERRER*DELTA*R***XX*1245319599", "REF*0B*SYNLIC1",
                "NM1*82*1*TESTDOCTOR*GAMMA*M***XX*1245319599", "PRV*PE*PXC*207R00000X", "REF*G2*SYNPROV1",
                "NM1*77*2*SYNTHETIC LAB*****XX*SYNTHETIC LAB", "N3*3 SPECIMEN ROAD", "N4*EXAMPLETOWN**AB 12*CA", "REF*LU*SITE2",
                "LX*1");
            AssertConsecutive(segments, "REF*6R*CLAIM-001-2", "NM1*DK*1*TESTORDERER*EPSILON", "REF*G2*SYNPROV2");

            var loops = FirstClaim(message).All_NM1_4;
            Assert.AreEqual("TESTREFERRER", loops.Loop_2310A.Single().NM1_ReferringProviderName.ReferringProviderLastName_03);
            Assert.AreEqual("M", loops.Loop_2310B.NM1_RenderingProviderName.RenderingProviderMiddleNameorInitial_05);
            Assert.AreEqual("SYNTHETIC LAB", loops.Loop_2310C.NM1_ServiceFacilityLocationName.LaboratoryorFacilityPrimaryIdentifier_09);
            var lines = FirstClaim(message).Loop_2400;
            Assert.IsNull(lines[0].All_NM1_6?.Loop_2420E);
            Assert.AreEqual("SYNPROV2", lines[1].All_NM1_6.Loop_2420E.REF_OrderingProviderSecondaryIdentification.Single().OrderingProviderSecondaryIdentifier_02);
        }

        [TestMethod]
        public void RenderingProviderWithoutNpiNeedsAnotherIdentifier()
        {
            var batch = TestData.Batch();
            batch.Claims[0].Rendering = new RenderingProvider { LastName = "TESTDOCTOR", FirstName = "GAMMA" };
            CollectionAssert.AreEqual(new[] { "NPI_INVALID" }, Codes(batch));
            batch.Validation = Claim837PValidationOptions.OutsideUnitedStates();
            CollectionAssert.AreEqual(new[] { "IDENTIFIER_MISSING" }, Codes(batch));

            batch.Validation = new Claim837PValidationOptions();
            foreach (var qualifier in new[] { "G2", "0B" })
            {
                batch.Claims[0].Rendering.SecondaryIds.Clear();
                batch.Claims[0].Rendering.SecondaryIds.Add(new SecondaryIdentifier(qualifier, "SYN-77"));
                var message = RoundTrip(batch, out var segments);
                AssertConsecutive(segments, "NM1*82*1*TESTDOCTOR*GAMMA", "REF*" + qualifier + "*SYN-77", "LX*1");
                var name = FirstClaim(message).All_NM1_4.Loop_2310B.NM1_RenderingProviderName;
                Assert.IsTrue(string.IsNullOrEmpty(name.IdentificationCodeQualifier_08) && string.IsNullOrEmpty(name.RenderingProviderIdentifier_09));
            }
        }

        [TestMethod]
        public void ProviderLoopsAreValidated()
        {
            var batch = TestData.Batch();
            var claim = batch.Claims[0];
            claim.Referring = new ReferringProvider { Npi = "1234567890" };
            claim.Referring.SecondaryIds.Add(new SecondaryIdentifier("LU", "X"));
            claim.Facility = new ServiceFacility();
            claim.Facility.SecondaryIds.Add(new SecondaryIdentifier("G2", ""));
            claim.ServiceLines[0].Ordering = new ReferringProvider();
            CollectionAssert.AreEquivalent(new[] { "REFERRING_NAME", "NPI_INVALID", "SECONDARY_ID_QUALIFIER", "FACILITY_NAME", "ADDRESS_MISSING", "SECONDARY_ID_VALUE", "ORDERING_NAME" }, Codes(batch));
        }

        [TestMethod]
        public void RelatedCausesAndAccidentDate()
        {
            var batch = TestData.Batch();
            var claim = batch.Claims[0];
            claim.RelatedCauses.Add("EM");
            claim.RelatedCauses.Add("AA");
            claim.AccidentCountry = "CA";
            claim.AccidentDate = new DateTime(2026, 11, 1);

            var parsed = FirstClaim(RoundTrip(batch, out var segments));
            AssertConsecutive(segments, "CLM*CLAIM-001*200***11:B:1*Y*A*Y*Y**EM:AA:::CA", "DTP*439*D8*20261101", "HI*ABK:J069*ABF:R5081");
            Assert.AreEqual("AA", parsed.CLM_ClaimInformation.RelatedCausesInformation_11.RelatedCausesCode_02);
            Assert.AreEqual("CA", parsed.CLM_ClaimInformation.RelatedCausesInformation_11.CountryCode_05);
            Assert.AreEqual("20261101", parsed.All_DTP.DTP_Date_Accident.AccidentDate_03);

            // Employment alone may be an illness, so it needs no accident date.
            claim.RelatedCauses.RemoveAt(1);
            claim.AccidentDate = null;
            RoundTrip(batch, out segments);
            CollectionAssert.Contains(segments, "CLM*CLAIM-001*200***11:B:1*Y*A*Y*Y**EM");
        }

        [TestMethod]
        public void RelatedCausesAreValidated()
        {
            var batch = TestData.Batch();
            var claim = batch.Claims[0];
            claim.RelatedCauses.Add("AA");
            CollectionAssert.AreEquivalent(new[] { "ACCIDENT_PLACE", "ACCIDENT_DATE_MISSING" }, Codes(batch));
            claim.RelatedCauses[0] = "ZZ";
            CollectionAssert.AreEquivalent(new[] { "RELATED_CAUSE_INVALID" }, Codes(batch));
            claim.RelatedCauses[0] = "OA";
            claim.AccidentDate = new DateTime(2026, 11, 18);
            CollectionAssert.AreEquivalent(new[] { "ACCIDENT_DATE_FUTURE" }, Codes(batch));
            claim.RelatedCauses.Clear();
            claim.AccidentDate = Today;
            CollectionAssert.AreEquivalent(new[] { "ACCIDENT_CAUSE_MISSING" }, Codes(batch));
        }

        [TestMethod]
        public void AccidentPlaceNeedsAStateOrAnotherCountry()
        {
            var batch = TestData.Batch();
            var claim = batch.Claims[0];
            claim.RelatedCauses.Add("AA");
            claim.AccidentDate = Today;
            claim.AccidentCountry = "US";
            CollectionAssert.AreEqual(new[] { "ACCIDENT_PLACE" }, Codes(batch));
            claim.AccidentState = ":1";
            CollectionAssert.AreEqual(new[] { "ACCIDENT_PLACE" }, Codes(batch));
            claim.AccidentState = "NY";
            Assert.AreEqual(0, Codes(batch).Length);
        }

        [TestMethod]
        public void PostalCodeWithLettersNeedsACountry()
        {
            var batch = ForeignBatch();
            batch.Billing.Address.Country = null;
            CollectionAssert.AreEqual(new[] { "POSTAL_CODE_COUNTRY" }, Codes(batch));
        }

        [TestMethod]
        public void DelimitersInNewValuesCannotBreakTheFile()
        {
            var batch = ForeignBatch();
            var claim = batch.Claims[0];
            batch.Billing.TaxIdValue = "SYN*A~1";
            batch.Billing.Address.PostalCode = "AB*12";
            claim.Referring = new ReferringProvider { LastName = "TEST*REFERRER", FirstName = "DEL:TA", MiddleName = "R^" };
            claim.Referring.SecondaryIds.Add(new SecondaryIdentifier("0B", "SYN~LIC"));
            claim.Facility = new ServiceFacility { Name = "SYNTHETIC~LAB", FreeTextId = "SYNTHETIC:LAB", Address = Foreign("3 SPECIMEN*ROAD") };
            var count = RoundTrip(batch, out var segments).Loop_2000A.Count;
            Assert.AreEqual(1, count);
            CollectionAssert.IsSubsetOf(new[] { "REF*EI*SYN A 1", "N4*EXAMPLETOWN**AB 12*CA", "NM1*DN*1*TEST REFERRER*DEL TA*R", "REF*0B*SYN LIC",
                "NM1*77*2*SYNTHETIC LAB*****XX*SYNTHETIC LAB", "N3*3 SPECIMEN ROAD" }, segments);

            // A value of nothing but delimiters would leave an empty required element.
            batch.Billing.TaxIdValue = "~";
            claim.Referring.LastName = "*";
            claim.Referring.SecondaryIds[0].Value = "*";
            claim.Facility.Name = ":";
            claim.Facility.FreeTextId = "**";
            CollectionAssert.AreEquivalent(new[] { "TIN_MISSING", "REFERRING_NAME", "SECONDARY_ID_VALUE", "FACILITY_NAME", "IDENTIFIER_MISSING" }, Codes(batch));
        }

        [TestMethod]
        public void HierarchyAndCountsAreRightWithMixedFamilies()
        {
            var batch = DefaultBatch();
            var twin = TestData.Claim("CLAIM-005", "TESTPATIENT", "OMEGA", "SYN0001");
            twin.Patient = Kid("Z");
            batch.Claims.Add(twin);
            batch.Claims[1].PregnancyIndicator = true;
            RoundTrip(batch, out var segments);
            CollectionAssert.AreEqual(
                new[] { "HL*1**20*1", "HL*2*1*22*1", "HL*3*2*23*0", "HL*4*1*22*0", "HL*5*1*22*0", "HL*6*1*22*1", "HL*7*6*23*0" },
                segments.Where(s => s.StartsWith("HL*")).ToArray());
            var st = Array.FindIndex(segments, s => s.StartsWith("ST*"));
            var se = Array.FindIndex(segments, s => s.StartsWith("SE*"));
            Assert.AreEqual("SE*" + (se - st + 1) + "*0001", segments[se]);
        }

        [TestMethod]
        public void PregnancyIndicatorIsWrittenOnlyForItsClaims()
        {
            var batch = TestData.Batch();
            var pregnant = TestData.Claim("CLAIM-002", "TESTPATIENT", "ALPHA", "SYN0001");
            pregnant.PregnancyIndicator = true;
            var dependent = TestData.Claim("CLAIM-003", "TESTPATIENT", "ALPHA", "SYN0001");
            dependent.Patient = Kid(null);
            dependent.PregnancyIndicator = true;
            batch.Claims.Add(pregnant);
            batch.Claims.Add(dependent);

            var subscribers = RoundTrip(batch, out var segments).Loop_2000A.Single().Loop_2000B;
            Assert.AreEqual(2, subscribers.Count);
            Assert.IsNull(subscribers[0].PAT_PatientInformation);
            Assert.AreEqual("CLAIM-001", subscribers[0].Loop_2300.Single().CLM_ClaimInformation.PatientControlNumber_01);
            Assert.AreEqual("Y", subscribers[0].Loop_2000C.Single().PAT_PatientInformation_2.PregnancyIndicator_09);
            Assert.AreEqual("Y", subscribers[1].PAT_PatientInformation.PregnancyIndicator_09);
            Assert.AreEqual("CLAIM-002", subscribers[1].Loop_2300.Single().CLM_ClaimInformation.PatientControlNumber_01);
            AssertConsecutive(segments, "PAT*********Y", "NM1*IL*1*TESTPATIENT*ALPHA****MI*SYN0001");
            Assert.AreEqual("SBR*P*18*GRP100******CI", segments[Array.IndexOf(segments, "PAT*********Y") - 1]);
        }

        [TestMethod]
        public void NamesAndContactAreIndependentAndTaxonomyIsOptional()
        {
            var batch = TestData.Batch();
            batch.Submitter.Name = "SYN SUBMITTER";
            batch.Submitter.ContactName = "SYN CONTACT";
            batch.Submitter.ContactPhone = "555 0199";
            batch.Receiver.Name = "SYN RECEIVER";
            batch.Billing.Name = "SYN BILLING";
            batch.Billing.TaxonomyCode = null;
            batch.Claims[0].Payer.Name = "SYN PAYER";
            batch.Claims[0].Rendering = new RenderingProvider { LastName = "TESTDOCTOR", Npi = TestData.RenderingNpi };

            RoundTrip(batch, out var segments);
            AssertConsecutive(segments, "NM1*41*2*SYN SUBMITTER*****46*SYNCLINIC", "PER*IC*SYN CONTACT*TE*5550199",
                "NM1*40*2*SYN RECEIVER*****46*SYNHOUSE", "HL*1**20*1", "NM1*85*2*SYN BILLING*****XX*1234567893");
            CollectionAssert.Contains(segments, "NM1*PR*2*SYN PAYER*****PI*PAYER01");
            Assert.IsFalse(segments.Any(s => s.StartsWith("PRV*")));
        }

        [TestMethod]
        public void PeopleWithTheSameMemberIdAreNotMerged()
        {
            var changes = new Dictionary<string, Action<Subscriber>>
            {
                ["last name"] = s => s.LastName = "OTHERPATIENT",
                ["first name"] = s => s.FirstName = "BETA",
                ["middle name"] = s => s.MiddleName = "B",
                ["birth date"] = s => s.DateOfBirth = new DateTime(2001, 1, 1),
                ["group number"] = s => s.GroupNumber = "GRP200",
            };
            foreach (var change in changes)
            {
                var batch = TestData.Batch();
                var second = TestData.Claim("CLAIM-002", "TESTPATIENT", "ALPHA", "SYN0001");
                change.Value(second.Subscriber);
                batch.Claims.Add(second);
                var subscribers = RoundTrip(batch, out _).Loop_2000A.Single().Loop_2000B;
                Assert.AreEqual(2, subscribers.Count, change.Key);
                Assert.AreEqual(second.Subscriber.LastName, subscribers[1].All_NM1_3.Loop_2010BA.NM1_SubscriberName.SubscriberLastName_03, change.Key);
                Assert.AreEqual(second.Subscriber.GroupNumber, subscribers[1].SBR_SubscriberInformation.SubscriberGrouporPolicyNumber_03, change.Key);
            }

            // The same person typed with other capitals is still one subscriber.
            var same = TestData.Batch();
            same.Claims.Add(TestData.Claim("CLAIM-002", "TestPatient", "Alpha ", "SYN0001"));
            Assert.AreEqual(1, RoundTrip(same, out _).Loop_2000A.Single().Loop_2000B.Count);
        }

        [TestMethod]
        public void DependentsWithDifferentMiddleNamesAreNotMerged()
        {
            var batch = TestData.Batch();
            batch.Claims[0].Patient = Kid("A");
            batch.Claims.Add(TestData.Claim("CLAIM-002", "TESTPATIENT", "ALPHA", "SYN0001"));
            batch.Claims[1].Patient = Kid("B");
            Assert.AreEqual(2, RoundTrip(batch, out _).Loop_2000A.Single().Loop_2000B.Single().Loop_2000C.Count);
        }

        [TestMethod]
        public void OneBadClaimCanBeIsolated()
        {
            var batch = DefaultBatch();
            batch.Claims[1].Diagnoses.Clear();
            batch.Claims[1].Rendering.Npi = "1";

            var ex = Assert.ThrowsException<ClaimValidationException>(() => Claim837PWriter.Write(batch, TestData.Options()));
            Assert.IsFalse(Claim837PValidator.HasBatchErrors(ex.Issues));
            CollectionAssert.AreEqual(new[] { 1 }, Claim837PValidator.ClaimsWithErrors(ex.Issues));
            Assert.IsTrue(ex.Issues.Where(i => i.Severity == IssueSeverity.Error).All(i => i.ClaimIndex == 1 && i.Path.StartsWith("Claims[1]")));

            batch.Claims.RemoveAt(1);
            RoundTrip(batch, out var segments);
            Assert.AreEqual(3, segments.Count(s => s.StartsWith("CLM*")));

            batch.Billing.Npi = null;
            var issues = Claim837PValidator.Validate(batch, Today);
            Assert.IsTrue(Claim837PValidator.HasBatchErrors(issues));
            Assert.AreEqual(0, Claim837PValidator.ClaimsWithErrors(issues).Count);
        }
    }
}
