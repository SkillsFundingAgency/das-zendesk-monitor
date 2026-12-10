using FluentAssertions;
using SFA.DAS.Zendesk.Monitor.Zendesk.Model;
using System;
using System.Collections.Generic;
using Xunit;

namespace SFA.DAS.Zendesk.Monitor.UnitTests
{
    public class TicketMapperTests
    {
        public static IEnumerable<object[]> ViaTestData => new List<object[]>
        {
            new object[]
            {
                new Via
                {
                    Channel = "voice",
                    Source = new Source { Rel = "inbound", },
                },
                "Phone call (inbound)"
            },
            new object[]
            {
                new Via
                {
                    Channel = "voice",
                    Source = new Source { Rel = "voicemail", },
                },
                "Voicemail"
            },
            new object[]
            {
                new Via
                {
                    Channel = "voice",
                    Source = new Source { Rel = "outbound", },
                },
                "Phone call (outbound)"
            },
            new object[]
            {
                new Via {Channel = "email"},
                "Mail"
            },
            new object[]
            {
                new Via { Channel = "chat" },
                "Chat"
            },
            new object[]
            {
                new Via { Channel = "web" },
                "Web Form"
            },
            new object[]
            {
                new Via { Channel = "twitter" },
                "Mail"
            },
            new object[]
            {
                new Via { Channel = "api" },
                "Mail"
            },
        };

        private static TicketResponse NewResponse() => new TicketResponse
        {
            Ticket = new Ticket
            {
                Id = 91760,
                Status = "hold",
                Subject = "Test subject",
                Description = "Test description",
                RequesterId = 11,
                OrganizationId = 22,
                Tags = new List<string> { "middleware_destination_itsm" },
                CustomFields = new[]
        {
                    new Field { Id = 1, Value = "as_payments" },
                    new Field { Id = 2, Value = null },
                },
            },
            Comments = new[]
    {
                new Comment
                {
                    Id = 100,
                    Body = "Escalation note text",
                    CreatedAt = new DateTimeOffset(2026, 12, 3, 10, 24, 5, TimeSpan.Zero),
                    Attachments = new[]
                    {
                        new Attachment { FileName = "image001.png", ContentUrl = new Uri("https://example.zendesk.com/attachments/1") },
                    },
                },
            },
            Users = new[] { new User { Id = 99, Name = "Someone else" }, new User { Id = 11, Name = "Test Requester", Email = "test@example.com" } },
            Organizations = new[] { new Organization { Id = 22, Name = "Test Organisation" } },
        };

        [Theory, MemberData(nameof(ViaTestData))]
        public void TestViaMapping(Via via, string viaText)
        {
            var ticket = new Ticket { Via = via };

            var mapped = TicketMapper.MapTicket(ticket);

            mapped.Via.Should().Be(viaText);
        }

        [Theory]
        [InlineData("middleware_destination_itsm", "itsm")]
        [InlineData("middleware_destination_pcrm", "pcrm")]
        [InlineData("some_other_tag", "itsm")] // default to "itsm"
        [InlineData("middleware_destination_", "")]  // ability to "unset" destination
        public void TestDestinationMapping(string tag, string destination)
        {
            var ticket = new Ticket
            {
                Tags = new List<string> { tag },
            };

            var mapped = TicketMapper.MapTicket(ticket);

            mapped.Destination.Should().Be(destination);
        }


        [Fact]
        public void Map_includes_escalation_notes_and_attachment_links()
        {
            var result = TicketMapper.Map(NewResponse());

            result.Ticket.Comments.Should().ContainSingle();
            var comment = result.Ticket.Comments[0];
            comment.Id.Should().Be(100);
            comment.Body.Should().Be("Escalation note text");
            comment.CreatedAt.Should().Be(new DateTimeOffset(2026, 12, 3, 10, 24, 5, TimeSpan.Zero));
            comment.Attachments.Should().ContainSingle();
            comment.Attachments[0].Filename.Should().Be("image001.png");
            comment.Attachments[0].Url.Should().Be(new Uri("https://example.zendesk.com/attachments/1"));
        }

        [Fact]
        public void Map_picks_requester_and_organisation_by_id()
        {
            var result = TicketMapper.Map(NewResponse());

            result.Ticket.Requester.Name.Should().Be("Test Requester");
            result.Ticket.Requester.Email.Should().Be("test@example.com");
            result.Ticket.Organization.Name.Should().Be("Test Organisation");
        }

        [Fact]
        public void Map_handles_missing_requester_and_organisation()
        {
            var response = NewResponse();
            response.Users = null;
            response.Organizations = null;

            var result = TicketMapper.Map(response);

            result.Ticket.Requester.Should().BeNull();
            result.Ticket.Organization.Should().BeNull();
        }

        [Fact]
        public void Map_skips_custom_fields_with_no_value()
        {
            var result = TicketMapper.Map(NewResponse());

            result.Ticket.CustomFields.Should().ContainSingle()
                .Which.Value.Should().Be("as_payments");
        }

        [Fact]
        public void Map_copies_ticket_fields()
        {
            var result = TicketMapper.Map(NewResponse());

            result.Ticket.Id.Should().Be(91760);
            result.Ticket.Status.Should().Be("hold");
            result.Ticket.Subject.Should().Be("Test subject");
            result.Ticket.Description.Should().Be("Test description");
            result.Ticket.Destination.Should().Be("itsm");
        }
    }
}