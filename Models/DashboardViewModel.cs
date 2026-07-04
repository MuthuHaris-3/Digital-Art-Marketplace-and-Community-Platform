using System;
using System.Collections.Generic;

namespace heart.Models
{
    public class DashboardViewModel
    {
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string ProfileImage { get; set; }
        
        // Overall Analytics
        public int TotalPosts { get; set; }
        public int TotalViews { get; set; }
        public int TotalLikes { get; set; }
        public int TotalComments { get; set; }
        public int TotalShares { get; set; }
        public int TotalSaved { get; set; }
        
        // Transaction Analytics
        public int TotalOrdersReceived { get; set; }
        public decimal TotalRevenue { get; set; }

        // Monetization Eligibility (Instagram/YouTube style)
        public int FollowersCount { get; set; }
        public int WeeklyUploadsCount { get; set; }
        public double LongVideoWatchHours { get; set; }
        public int TotalReelViews { get; set; }
        public bool IsMonetized { get; set; } // Current status
        public bool IsEligibleForMonetization { get; set; } // Can apply
        public string MonetizationStatus { get; set; } = "None";
        public decimal EarningsBalance { get; set; } = 0.00m;
        public decimal WithdrawnAmount { get; set; } = 0.00m;

        public List<DashboardPostItemViewModel> Posts { get; set; } = new List<DashboardPostItemViewModel>();
    }

    public class DashboardPostItemViewModel
    {
        public int PostId { get; set; }
        public string Title { get; set; }
        public string MediaUrl { get; set; } // Image or Video URL
        public string PostType { get; set; } // Post, Reel, Video
        public DateTime CreatedAt { get; set; }
        
        public int Views { get; set; }
        public int Likes { get; set; }
        public int Comments { get; set; }
        public int RepliedComments { get; set; } // Derived from Comments where ParentCommentId IS NOT NULL
        public int Shares { get; set; }
        public int Saves { get; set; }
    }
}
