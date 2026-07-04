using System;

namespace heart.Models
{
    public class CommentViewModel
    {
        public int CommentId { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string ProfileImage { get; set; }
        public string CommentText { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? ParentCommentId { get; set; }
        public int LikesCount { get; set; }
        public bool IsLiked { get; set; }
        public bool IsLikedByAuthor { get; set; }
        public string PostOwnerProfileImage { get; set; } // For the author mini heart icon
    }
}
