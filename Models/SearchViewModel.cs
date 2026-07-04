using System.Collections.Generic;

namespace heart.Models
{
    public class SearchViewModel
    {
        public string Query { get; set; }
        public string ActiveTab { get; set; } // "top", "accounts", "tags", "content"
        public List<User> Users { get; set; } = new List<User>();
        public List<Post> Posts { get; set; } = new List<Post>();
        public List<string> Tags { get; set; } = new List<string>();
    }
}
