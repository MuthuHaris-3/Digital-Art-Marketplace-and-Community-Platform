using System;
using System.Collections.Generic;

namespace heart.Models
{
    public class Conversation
    {
        public int ConversationId { get; set; }
        public bool IsGroup { get; set; }
        public DateTime LastMessageAt { get; set; } = DateTime.Now;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<Message> Messages { get; set; } = new List<Message>();
        public List<ConversationParticipant> Participants { get; set; } = new List<ConversationParticipant>();
    }

    public class ConversationParticipant
    {
        public int ParticipantId { get; set; }
        public int ConversationId { get; set; }
        public int UserId { get; set; }
        public string Folder { get; set; } = "Primary"; // Primary, General, Requests
        public bool IsMuted { get; set; }
        public DateTime JoinedAt { get; set; } = DateTime.Now;

        public User User { get; set; }
    }
}
