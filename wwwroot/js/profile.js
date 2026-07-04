// =============================================
// Profile.js - Instagram-like Profile Functionality
// =============================================

let currentPostId = null;
let currentPostData = null;
const loggedInUserId = document.querySelector('meta[name="current-user-id"]')?.content || "";

// =============================================
// Tab Switching
// =============================================
function switchTab(tabId, element) {
    document.querySelectorAll('.tab-item').forEach(el => el.classList.remove('active'));
    element.classList.add('active');
    document.querySelectorAll('.grid-container').forEach(el => el.classList.remove('active'));
    const targetGrid = document.getElementById(tabId);
    if (targetGrid) targetGrid.classList.add('active');
    const tabArea = document.querySelector('.profile-tabs');
    if (tabArea) {
        const rect = tabArea.getBoundingClientRect();
        if (rect.top < 0) tabArea.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
}

// =============================================
// Menu Modal
// =============================================
function openMenu() {
    const el = document.getElementById('menuOverlay');
    if (el) el.style.display = 'flex';
}

function closeMenu(e) {
    if (e.target === e.currentTarget || e.target.innerText === "Cancel") {
        const el = document.getElementById('menuOverlay');
        if (el) el.style.display = 'none';
    }
}

// =============================================
// Follow/Unfollow
// =============================================
async function toggleFollow(targetUserId) {
    const followBtn = document.getElementById('followBtn');
    if (!followBtn) return;
    const originalText = followBtn.textContent;
    followBtn.disabled = true;
    followBtn.textContent = '...';

    try {
        const response = await fetch('/Profile/ToggleFollow?targetUserId=' + targetUserId, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' }
        });
        const data = await response.json();
        if (data.success) {
            followBtn.textContent = data.isFollowing ? 'Following' : 'Follow';
            followBtn.classList.toggle('following', data.isFollowing);
            const countEl = document.getElementById('followerCount');
            if (countEl) countEl.textContent = data.followerCount;
        } else {
            followBtn.textContent = originalText;
            alert(data.message || 'Failed to update follow status');
        }
    } catch (error) {
        console.error('Error:', error);
        followBtn.textContent = originalText;
        alert('An error occurred. Please try again.');
    } finally {
        followBtn.disabled = false;
    }
}

// =============================================
// Grid Post Options (Three-Dot Menu)
// =============================================
function toggleGridOptions(event, postId) {
    event.stopPropagation();
    const dropdown = document.getElementById(`gridOptions-${postId}`);
    if (!dropdown) return;
    const isOpen = dropdown.style.display === 'block';
    // Close all other dropdowns first
    document.querySelectorAll('.grid-options-dropdown').forEach(d => { d.style.display = 'none'; });
    if (!isOpen) dropdown.style.display = 'block';
}

// Delete post directly from grid
async function deleteGridPost(postId) {
    if (!postId) return;
    if (confirm('Are you sure you want to delete this post? This action cannot be undone.')) {
        try {
            const form = document.createElement('form');
            form.method = 'POST';
            form.action = `/Post/Delete/${postId}`;
            document.body.appendChild(form);
            form.submit();
        } catch (error) {
            console.error('Error deleting post:', error);
            alert('Failed to delete post.');
        }
    }
}

// =============================================
// Post Modal - The Core Click Handler
// =============================================
function handleProfilePostClick(postId, postType, profileUserId) {
    openPostModal(postId);
}

async function openPostModal(postId) {
    currentPostId = postId;

    const postModal = document.getElementById('postModal');
    if (!postModal) { alert('Modal not found in page'); return; }

    // Show loading state immediately
    postModal.style.display = 'flex';
    const container = document.getElementById('postModalMediaContainer');
    if (container) {
        container.innerHTML = `<div style="display:flex;align-items:center;justify-content:center;width:100%;height:100%;color:white;font-size:14px;">Loading...</div>`;
    }

    try {
        const response = await fetch(`/Profile/GetPostDetails?postId=${postId}&_t=${Date.now()}`);
        if (!response.ok) {
            throw new Error(`Server returned ${response.status}: ${response.statusText}`);
        }
        const data = await response.json();

        if (!data.success) {
            postModal.style.display = 'none';
            alert(data.message || 'Failed to load post');
            return;
        }

        currentPostData = data.post;

        // Set media
        if (container) {
            const hasVideo = data.post.videoUrl && data.post.videoUrl.trim() !== '';
            if (!hasVideo) {
                container.innerHTML = `<img src="${data.post.imageUrl}" alt="${data.post.title}" style="max-width:100%;max-height:90vh;object-fit:contain;">`;
            } else {
                container.innerHTML = `
                    <div class="video-player-container" style="width:100%;height:100%;position:relative;"
                         data-post-id="${data.post.postId}"
                         data-post-type="${data.post.postType}"
                         data-trim-start="0"
                         data-trim-end="0"
                         data-autoplay="true">
                        <video src="${data.post.videoUrl}"
                               preload="auto"
                               autoplay
                               muted
                               playsinline
                               loop
                               style="width:100%;height:100%;object-fit:contain;display:block;">
                        </video>
                        <div class="video-overlay-play" style="position:absolute;top:50%;left:50%;transform:translate(-50%,-50%);pointer-events:none;opacity:0;transition:opacity 0.2s;">
                            <svg fill="white" width="60" height="60" viewBox="0 0 24 24"><path d="M8 5v14l11-7z"/></svg>
                        </div>
                        <div class="video-controls" style="position:absolute;bottom:0;left:0;right:0;background:linear-gradient(transparent,rgba(0,0,0,0.7));padding:10px;">
                            <div class="progress-area" style="height:3px;background:rgba(255,255,255,0.3);cursor:pointer;margin-bottom:8px;border-radius:3px;">
                                <div class="progress-bar" style="height:100%;background:#fff;width:0%;border-radius:3px;"></div>
                            </div>
                            <div class="controls-main" style="display:flex;justify-content:space-between;align-items:center;">
                                <div class="left-controls" style="display:flex;align-items:center;gap:10px;">
                                    <button class="control-btn play-pause" style="background:none;border:none;cursor:pointer;padding:0;color:white;">
                                        <svg fill="white" width="22" height="22" viewBox="0 0 24 24"><path d="M8 5v14l11-7z"/></svg>
                                    </button>
                                    <div class="time-display" style="color:white;font-size:12px;font-family:sans-serif;">
                                        <span class="current-time">0:00</span> / <span class="total-duration">0:00</span>
                                    </div>
                                </div>
                                <div class="right-controls" style="display:flex;align-items:center;gap:8px;">
                                    <button class="control-btn mute-btn" style="background:none;border:none;cursor:pointer;padding:0;color:white;">
                                        <svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M3 9v6h4l5 5V4L7 9H3zm13.5 3c0-1.77-1.02-3.29-2.5-4.03v8.05c1.48-.73 2.5-2.25 2.5-4.02z"/></svg>
                                    </button>
                                    <input type="range" class="volume-slider" min="0" max="1" step="0.05" value="1"
                                           style="width:60px;accent-color:white;cursor:pointer;">
                                    <button class="control-btn fullscreen-btn" style="background:none;border:none;cursor:pointer;padding:0;color:white;">
                                        <svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M7 14H5v5h5v-2H7v-3zm-2-4h2V7h3V5H5v5zm12 7h-3v2h5v-5h-2v3zM14 5v2h3v3h2V5h-5z"/></svg>
                                    </button>
                                </div>
                            </div>
                        </div>
                    </div>
                `;
                // Force video play after DOM is ready
                requestAnimationFrame(() => {
                    const vid = container.querySelector('video');
                    if (vid) {
                        vid.muted = true;
                        vid.play().catch(e => console.warn('Autoplay blocked:', e));
                    }
                    if (typeof initializeHeartPlayers === 'function') {
                        initializeHeartPlayers();
                    }
                });
            }
        }

        // Set user info
        const userImg = document.getElementById('postModalUserImage');
        const userNameEl = document.getElementById('postModalUserName');
        const profileUrl = `/Profile/Index?userId=${data.post.userId}`;
        if (userImg) { userImg.src = data.post.artistProfileImage; userImg.onclick = () => window.location.href = profileUrl; }
        if (userNameEl) { userNameEl.textContent = data.post.artistName; userNameEl.onclick = () => window.location.href = profileUrl; }

        const dateSpan = document.getElementById('postModalDate');
        if (dateSpan && data.post.createdAt) {
            const fmt = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', hour: 'numeric', minute: '2-digit', hour12: true });
            dateSpan.textContent = fmt.format(new Date(data.post.createdAt)).replace(',', ' •');
        }

        // Follow button
        const followBtn = document.getElementById('postModalFollowBtn');
        if (followBtn) {
            if (data.post.userId && loggedInUserId != data.post.userId) {
                followBtn.style.display = 'block';
                followBtn.setAttribute('data-target-user-id', data.post.userId);
                followBtn.textContent = data.post.isFollowing ? 'Following' : 'Follow';
                followBtn.classList.toggle('following', data.post.isFollowing);
            } else {
                followBtn.style.display = 'none';
            }
        }

        // Options menu (own posts only)
        const optionsContainer = document.getElementById('postModalOptionsContainer');
        if (optionsContainer) {
            optionsContainer.style.display = (data.post.userId && loggedInUserId == data.post.userId) ? 'block' : 'none';
            const dropdown = document.getElementById('postOptionsMenuDropdown');
            if (dropdown) dropdown.style.display = 'none';
        }

        // Like button
        const likeBtn = document.getElementById('likeBtn');
        if (likeBtn) {
            likeBtn.classList.toggle('liked', data.post.isLiked);
            const svg = likeBtn.querySelector('svg');
            if (svg) svg.setAttribute('fill', data.post.isLiked ? '#ff3040' : 'none');
        }

        // Like count
        const likeCountEl = document.getElementById('modalLikeCount');
        if (likeCountEl) likeCountEl.textContent = (data.post.likesCount || 0) + ' likes';

        // Save button
        const saveBtn = document.getElementById('saveBtn');
        if (saveBtn) {
            saveBtn.classList.toggle('saved', data.post.isSaved);
            const svg = saveBtn.querySelector('svg');
            if (svg) svg.setAttribute('fill', data.post.isSaved ? '#0095f6' : 'none');
        }

        // Price section
        const priceSection = document.getElementById('postModalPriceSection');
        if (priceSection) {
            if (data.post.isForSale && data.post.price > 0 && !data.post.isSold) {
                priceSection.style.display = 'block';
                priceSection.innerHTML = `
                    <div style="display:flex;justify-content:space-between;align-items:center;">
                        <span style="font-weight:700;color:#28a745;font-size:1.1rem;">RS ${data.post.price}</span>
                        <button id="modalBuyBtn" class="buy-btn" style="padding:5px 15px;font-size:12px;">Buy Now</button>
                    </div>`;
                const buyBtn = document.getElementById('modalBuyBtn');
                if (buyBtn) buyBtn.onclick = () => window.location.href = `/Cart/Checkout?postId=${data.post.postId}`;
            } else if (data.post.isSold) {
                priceSection.style.display = 'block';
                priceSection.innerHTML = '<span style="background:rgba(255,118,117,0.1);color:#ff7675;padding:5px 10px;border-radius:5px;font-weight:bold;border:1px solid rgba(255,118,117,0.2);">SOLD</span>';
            } else if (!data.post.isForSale) {
                priceSection.style.display = 'block';
                priceSection.innerHTML = '<span style="background:rgba(108,93,211,0.1);color:#6C5DD3;padding:5px 10px;border-radius:5px;font-weight:bold;border:1px solid rgba(108,93,211,0.2);text-transform:uppercase;font-size:0.8rem;">NOT FOR SALE</span>';
            } else {
                priceSection.style.display = 'none';
            }
        }

        // Share button
        const shareBtn = document.getElementById('modalShareBtn');
        if (shareBtn) shareBtn.onclick = () => sharePost(data.post.title, data.post.postId);

        // Cart button
        const cartBtn = document.getElementById('modalCartBtn');
        if (cartBtn) {
            if (data.post.price > 0 && !data.post.isSold) {
                cartBtn.style.display = 'flex';
                cartBtn.onclick = () => addToCartModal(data.post.postId);
            } else {
                cartBtn.style.display = 'none';
            }
        }

        // Download button
        const downloadBtn = document.getElementById('modalDownloadBtn');
        if (downloadBtn) {
            if (data.post.allowDownload) {
                downloadBtn.style.display = 'flex';
                downloadBtn.onclick = () => {
                    const url = data.post.videoUrl || data.post.imageUrl;
                    const a = document.createElement('a');
                    a.href = url;
                    a.download = data.post.title;
                    a.target = '_blank';
                    a.click();
                };
            } else {
                downloadBtn.style.display = 'none';
            }
        }

        // Description
        const descContainer = document.getElementById('modalPostDescription');
        if (descContainer) {
            const description = data.post.description || '';
            if (description) {
                descContainer.style.display = 'block';
                if (description.length > 80) {
                    descContainer.innerHTML = `<span class="desc-text">${description.substring(0, 80)}... </span><span class="more-link" style="color:var(--accent-color);cursor:pointer;font-weight:700;" onclick="this.previousElementSibling.innerText='${description.replace(/'/g, "\\'")}';this.remove()">more</span>`;
                } else {
                    descContainer.textContent = description;
                }
            } else {
                descContainer.style.display = 'none';
            }
        }

        // Comments
        renderModalComments(data.comments || [], data.post.userId, data.post.postId);

    } catch (error) {
        console.error('Error in openPostModal:', error);
        if (postModal) postModal.style.display = 'none';
        alert('Failed to load post: ' + error.message);
    }
}

function closePostModal() {
    const postModal = document.getElementById('postModal');
    if (!postModal) return;

    const container = document.getElementById('postModalMediaContainer');
    if (container) {
        const video = container.querySelector('video');
        if (video) {
            video.pause();
            video.src = '';
            video.load();
        }
        container.innerHTML = '';
    }

    postModal.style.display = 'none';
    currentPostId = null;
    currentPostData = null;
}

// =============================================
// Post Options (Modal - three-dot menu)
// =============================================
function togglePostOptionsMenu(event) {
    if (event) event.stopPropagation();
    const dropdown = document.getElementById('postOptionsMenuDropdown');
    if (dropdown) dropdown.style.display = dropdown.style.display === 'block' ? 'none' : 'block';
}

function redirectToEditPost() {
    if (currentPostId) window.location.href = `/Post/Edit/${currentPostId}`;
}

async function deletePostDirectly() {
    if (!currentPostId) return;
    if (confirm('Are you sure you want to delete this post? This action cannot be undone.')) {
        const form = document.createElement('form');
        form.method = 'POST';
        form.action = `/Post/Delete/${currentPostId}`;
        document.body.appendChild(form);
        form.submit();
    }
}

// =============================================
// Like/Unlike in Modal
// =============================================
async function toggleLikeModal() {
    if (!currentPostId) return;

    const likeBtn = document.getElementById('likeBtn');
    const likeCountEl = document.getElementById('modalLikeCount');

    try {
        const response = await fetch('/Profile/ToggleLike?postId=' + currentPostId, { method: 'POST' });
        const data = await response.json();

        if (data.success) {
            if (likeBtn) {
                likeBtn.classList.toggle('liked', data.isLiked);
                const svg = likeBtn.querySelector('svg');
                if (svg) svg.setAttribute('fill', data.isLiked ? '#ff3040' : 'none');
            }
            if (likeCountEl) likeCountEl.textContent = data.likeCount + ' likes';
            if (currentPostData) {
                currentPostData.isLiked = data.isLiked;
                currentPostData.likesCount = data.likeCount;
            }
        } else {
            alert(data.message || 'Failed to update like status');
        }
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred. Please try again.');
    }
}

// =============================================
// Follow/Unfollow in Modal
// =============================================
async function toggleFollowModal() {
    const followBtn = document.getElementById('postModalFollowBtn');
    if (!followBtn) return;
    const targetUserId = followBtn.getAttribute('data-target-user-id');
    if (!targetUserId) return;

    const originalText = followBtn.textContent;
    followBtn.disabled = true;
    followBtn.textContent = '...';

    try {
        const response = await fetch('/Profile/ToggleFollow?targetUserId=' + targetUserId, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' }
        });
        const data = await response.json();
        if (data.success) {
            followBtn.textContent = data.isFollowing ? 'Following' : 'Follow';
            followBtn.classList.toggle('following', data.isFollowing);
        } else {
            followBtn.textContent = originalText;
            alert(data.message || 'Failed to update follow status');
        }
    } catch (error) {
        console.error('Error:', error);
        followBtn.textContent = originalText;
        alert('An error occurred. Please try again.');
    } finally {
        followBtn.disabled = false;
    }
}

// =============================================
// Save/Unsave in Modal
// =============================================
async function toggleSaveModal() {
    if (!currentPostId) return;
    const saveBtn = document.getElementById('saveBtn');
    try {
        const response = await fetch('/Profile/ToggleSavePost', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ postId: currentPostId })
        });
        const data = await response.json();
        if (data.success) {
            if (saveBtn) {
                saveBtn.classList.toggle('saved', data.isSaved);
                const svg = saveBtn.querySelector('svg');
                if (svg) svg.setAttribute('fill', data.isSaved ? '#0095f6' : 'none');
            }
            if (currentPostData) currentPostData.isSaved = data.isSaved;
        } else {
            alert(data.message || 'Failed to update save status');
        }
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred. Please try again.');
    }
}

// =============================================
// Comment Rendering
// =============================================
function renderModalComments(comments, postOwnerId, postId) {
    const list = document.getElementById('postComments');
    if (!list) return;

    if (!comments || comments.length === 0) {
        list.innerHTML = `<div style="text-align:center;color:var(--text-secondary);padding:20px;">No comments yet.</div>`;
        return;
    }

    const parents = comments.filter(c => !c.parentCommentId);
    const repliesMap = {};
    comments.filter(c => c.parentCommentId).forEach(c => {
        if (!repliesMap[c.parentCommentId]) repliesMap[c.parentCommentId] = [];
        repliesMap[c.parentCommentId].push(c);
    });

    list.innerHTML = parents.map(c => renderSingleComment(c, repliesMap[c.commentId] || [], postOwnerId, postId)).join('');
}

function renderSingleComment(c, replies, postOwnerId, postId, isReply = false) {
    const isAuthor = loggedInUserId == c.userId;
    const isPostOwner = loggedInUserId == postOwnerId;

    return `
        <div class="reel-comment-wrapper ${isReply ? 'is-reply' : ''} ${c.isPinned ? 'is-pinned' : ''}">
            <div class="reel-comment-item" data-comment-id="${c.commentId}">
                <img src="${c.userProfileImage || '/images/lego_avatars/lego_1.png'}" class="comment-user-img" alt="${c.userName}">
                <div class="comment-content">
                    <div class="comment-main">
                        <span class="comment-user-name">${c.userName}</span>
                        ${c.isPinned ? `<span class="pinned-badge">📌 Pinned</span>` : ''}
                        <span class="comment-text">${c.commentText}</span>
                    </div>
                    <div class="comment-footer">
                        <span class="comment-time">${c.createdAt || 'Just now'}</span>
                        <span class="comment-likes-count">${c.likesCount > 0 ? c.likesCount + ' likes' : ''}</span>
                        <div class="comment-actions">
                            <span class="comment-action like-btn ${c.isLiked ? 'liked' : ''}" onclick="toggleCommentLike(${c.commentId}, this)">
                                <svg width="12" height="12" viewBox="0 0 24 24" fill="${c.isLiked ? 'currentColor' : 'none'}" stroke="currentColor" stroke-width="2"><path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z"></path></svg>
                            </span>
                            <span class="comment-action" onclick="prepareReplyModal(${c.commentId}, '${c.userName}')">Reply</span>
                        </div>
                        <div class="comment-more-options">
                            <button class="more-btn" onclick="toggleCommentMenuModal(event, ${c.commentId})">⋮</button>
                            <div class="comment-menu" id="menu-${c.commentId}">
                                ${isAuthor ? `<div class="menu-item" onclick="editCommentModal(${c.commentId}, '${c.commentText.replace(/'/g, "\\'")}')">Edit</div>` : ''}
                                ${(isAuthor || isPostOwner) ? `<div class="menu-item delete" onclick="deleteCommentModal(${c.commentId}, ${postId})">Delete</div>` : ''}
                                ${isPostOwner ? `<div class="menu-item pin-action" onclick="togglePinCommentModal(${c.commentId}, ${postId})">${c.isPinned ? 'Unpin' : 'Pin'}</div>` : ''}
                            </div>
                        </div>
                    </div>
                </div>
            </div>
            ${replies.length > 0 ? `<div class="replies-container">${replies.map(r => renderSingleComment(r, [], postOwnerId, postId, true)).join('')}</div>` : ''}
        </div>
    `;
}

function toggleCommentMenuModal(event, commentId) {
    event.stopPropagation();
    const menu = document.getElementById(`menu-${commentId}`);
    if (!menu) return;
    document.querySelectorAll('.comment-menu').forEach(m => { if (m.id !== `menu-${commentId}`) m.classList.remove('show'); });
    menu.classList.toggle('show');
}

async function toggleCommentLike(commentId, btn) {
    try {
        const response = await fetch('/Profile/ToggleCommentLike', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId })
        });
        const data = await response.json();
        if (data.success) {
            btn.classList.toggle('liked', data.isLiked);
            const svg = btn.querySelector('svg');
            if (svg) svg.setAttribute('fill', data.isLiked ? 'currentColor' : 'none');
            const countEl = btn.closest('.comment-footer').querySelector('.comment-likes-count');
            if (countEl) countEl.innerText = data.likesCount > 0 ? data.likesCount + ' likes' : '';
        }
    } catch (err) { console.error(err); }
}

async function togglePinCommentModal(commentId, postId) {
    try {
        const response = await fetch('/Profile/TogglePinComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId, postId })
        });
        const data = await response.json();
        if (data.success && currentPostData) {
            const resp = await fetch(`/Profile/GetComments?postId=${postId}`);
            const commentsData = await resp.json();
            if (commentsData.success) renderModalComments(commentsData.comments, currentPostData.userId, postId);
        }
    } catch (err) { console.error(err); }
}

async function editCommentModal(commentId, oldText) {
    const newText = prompt("Edit your comment:", oldText);
    if (!newText || newText === oldText) return;
    try {
        const response = await fetch('/Profile/EditComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId, commentText: newText })
        });
        const data = await response.json();
        if (data.success) {
            const commentItem = document.querySelector(`.reel-comment-item[data-comment-id="${commentId}"]`);
            if (commentItem) commentItem.querySelector('.comment-text').innerText = newText;
        }
    } catch (err) { console.error(err); }
}

async function deleteCommentModal(commentId, postId) {
    if (!confirm("Delete this comment?")) return;
    try {
        const response = await fetch('/Profile/DeleteComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId })
        });
        const data = await response.json();
        if (data.success) {
            const item = document.querySelector(`.reel-comment-item[data-comment-id="${commentId}"]`);
            if (item) {
                const wrapper = item.closest('.reel-comment-wrapper');
                if (wrapper) wrapper.remove();
            }
        }
    } catch (err) { console.error(err); }
}

let modalParentCommentId = null;
function prepareReplyModal(commentId, userName) {
    modalParentCommentId = commentId;
    const input = document.getElementById('commentInput');
    if (input) { input.placeholder = `Replying to @${userName}...`; input.focus(); }
}

async function addComment() {
    if (!currentPostId) return;
    const commentInput = document.getElementById('commentInput');
    const commentText = commentInput ? commentInput.value.trim() : '';
    if (!commentText) return;

    try {
        const response = await fetch('/Profile/AddComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ PostId: currentPostId, CommentText: commentText, ParentCommentId: modalParentCommentId })
        });
        const data = await response.json();
        if (data.success) {
            if (commentInput) { commentInput.value = ''; commentInput.placeholder = "Add a comment..."; }
            modalParentCommentId = null;
            const resp = await fetch(`/Profile/GetComments?postId=${currentPostId}`);
            const commentsData = await resp.json();
            if (commentsData.success && currentPostData) {
                renderModalComments(commentsData.comments, currentPostData.userId, currentPostId);
            }
            const commentsContainer = document.getElementById('postComments');
            if (commentsContainer) commentsContainer.scrollTop = commentsContainer.scrollHeight;
        } else {
            alert(data.message || 'Failed to add comment');
        }
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred. Please try again.');
    }
}

// =============================================
// Share / Cart
// =============================================
function sharePost(title, postId) {
    const shareUrl = window.location.origin + '/Home/Index?postId=' + postId;
    if (navigator.share) {
        navigator.share({ title, url: shareUrl }).catch(console.error);
    } else {
        navigator.clipboard.writeText(shareUrl).then(() => showToast('Link Copied!')).catch(console.error);
    }
}

function showToast(message) {
    let toast = document.getElementById('toast');
    if (!toast) {
        toast = document.createElement('div');
        toast.id = 'toast';
        toast.style.cssText = 'position:fixed;bottom:30px;left:50%;transform:translateX(-50%) translateY(100px);background:#333;color:#fff;padding:12px 24px;border-radius:30px;font-weight:600;box-shadow:0 10px 30px rgba(0,0,0,0.4);opacity:0;transition:all 0.4s;z-index:9999;';
        document.body.appendChild(toast);
    }
    toast.textContent = message;
    toast.style.display = 'block';
    setTimeout(() => { toast.style.transform = 'translateX(-50%) translateY(0)'; toast.style.opacity = '1'; }, 10);
    setTimeout(() => { toast.style.transform = 'translateX(-50%) translateY(100px)'; toast.style.opacity = '0'; }, 3000);
}

async function addToCartModal(postId) {
    try {
        const response = await fetch(`/Cart/AddToCart?postId=${postId}`, { method: 'POST' });
        const data = await response.json();
        if (data.success) {
            showToast('Added to cart!');
            if (typeof updateCartCount === 'function') updateCartCount();
        } else {
            alert(data.message || 'Failed to add to cart');
        }
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred. Please try again.');
    }
}

// =============================================
// Story Upload
// =============================================
function openStoryUpload() {
    const el = document.getElementById('storyUploadModal');
    if (el) el.style.display = 'flex';
}

function closeStoryUpload() {
    const el = document.getElementById('storyUploadModal');
    if (el) el.style.display = 'none';
    const fi = document.getElementById('storyFileInput');
    if (fi) fi.value = '';
}

async function uploadStory() {
    const fileInput = document.getElementById('storyFileInput');
    const file = fileInput ? fileInput.files[0] : null;
    if (!file) { alert('Please select a file'); return; }
    const formData = new FormData();
    formData.append('media', file);
    try {
        const response = await fetch('/Profile/UploadStory', { method: 'POST', body: formData });
        const data = await response.json();
        if (data.success) { alert('Story uploaded!'); closeStoryUpload(); location.reload(); }
        else alert(data.message || 'Failed to upload story');
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred while uploading the story');
    }
}

// =============================================
// View Stories
// =============================================
let currentStories = [];
let currentStoryIndex = 0;
let storyInterval = null;
let isCurrentStoryOwner = false;
const STORY_DURATION = 5000;

async function viewStories(userId) {
    const userNameEl = document.querySelector('.username');
    const profileImgEl = document.querySelector('.profile-img-lg');
    const userName = userNameEl ? userNameEl.textContent : '';
    const profileImg = profileImgEl ? profileImgEl.src : '';

    const currentUserMeta = document.querySelector('meta[name="current-user-id"]');
    const cuid = currentUserMeta ? currentUserMeta.content : "";
    isCurrentStoryOwner = (cuid == userId);

    try {
        const response = await fetch(`/Profile/GetActiveStories?userId=${userId}`);
        const data = await response.json();
        if (data.success && data.stories.length > 0) {
            currentStories = data.stories;
            currentStoryIndex = 0;
            const nameEl = document.getElementById('storyHeaderName');
            const imgEl = document.getElementById('storyHeaderImg');
            if (nameEl) nameEl.innerText = userName;
            if (imgEl) imgEl.src = profileImg;
            const viewer = document.getElementById('storyViewer');
            if (viewer) viewer.style.display = 'flex';
            setupStoryProgress();
            showStory(0);
        } else {
            alert('No active stories');
        }
    } catch (error) {
        console.error('Error:', error);
        alert('An error occurred while loading stories');
    }
}

function setupStoryProgress() {
    const container = document.getElementById('storyProgress');
    if (!container) return;
    container.innerHTML = '';
    currentStories.forEach(() => {
        const bar = document.createElement('div');
        bar.className = 'story-progress-bar';
        bar.innerHTML = '<div class="story-progress-fill"></div>';
        container.appendChild(bar);
    });
}

function showStory(index) {
    if (index < 0 || index >= currentStories.length) { closeStoryViewer(); return; }
    currentStoryIndex = index;
    const story = currentStories[index];
    const img = document.getElementById('storyImage');
    const video = document.getElementById('storyVideo');
    const optionsBtn = document.getElementById('storyOptionsBtn');

    if (optionsBtn) optionsBtn.style.display = isCurrentStoryOwner ? 'block' : 'none';

    const fills = document.querySelectorAll('.story-progress-fill');
    fills.forEach((fill, i) => { fill.style.transition = 'none'; fill.style.width = i < index ? '100%' : '0%'; });

    if (story.mediaType === 'Video') {
        if (img) img.style.display = 'none';
        if (video) {
            video.style.display = 'block';
            video.src = story.mediaUrl;
            video.muted = false;
            video.onloadedmetadata = () => {
                video.play().catch(() => { video.muted = true; video.play(); });
                startProgress(video.duration * 1000);
            };
            video.onclick = () => { video.muted = !video.muted; };
        }
    } else {
        if (video) { video.pause(); video.style.display = 'none'; }
        if (img) { img.style.display = 'block'; img.src = story.mediaUrl; }
        startProgress(STORY_DURATION);
    }
}

async function deleteCurrentStory() {
    if (!isCurrentStoryOwner) return;
    closeStoryOptions();
    const video = document.getElementById('storyVideo');
    if (video) video.pause();
    if (storyInterval) clearTimeout(storyInterval);
    if (!confirm('Delete this story?')) {
        if (currentStories[currentStoryIndex].mediaType === 'Video' && video) video.play();
        else startProgress(STORY_DURATION);
        return;
    }
    const storyId = currentStories[currentStoryIndex].StoryId;
    try {
        const response = await fetch(`/Profile/DeleteStory?storyId=${storyId}`, { method: 'POST' });
        const data = await response.json();
        if (data.success) {
            currentStories.splice(currentStoryIndex, 1);
            if (currentStories.length === 0) { closeStoryViewer(); location.reload(); }
            else {
                if (currentStoryIndex >= currentStories.length) currentStoryIndex = currentStories.length - 1;
                setupStoryProgress();
                showStory(currentStoryIndex);
            }
        } else alert(data.message || 'Failed to delete story');
    } catch (error) { console.error('Error:', error); alert('An error occurred while deleting.'); }
}

function openStoryOptions() {
    const video = document.getElementById('storyVideo');
    if (video) video.pause();
    if (storyInterval) clearTimeout(storyInterval);
    const el = document.getElementById('storyOptionsModal');
    if (el) el.style.display = 'flex';
}

function closeStoryOptions() {
    const el = document.getElementById('storyOptionsModal');
    if (el) el.style.display = 'none';
    if (currentStories[currentStoryIndex] && currentStories[currentStoryIndex].mediaType === 'Video') {
        const video = document.getElementById('storyVideo');
        if (video) video.play();
    } else {
        startProgress(STORY_DURATION);
    }
}

function startProgress(duration) {
    const fills = document.querySelectorAll('.story-progress-fill');
    const fill = fills[currentStoryIndex];
    if (!fill) return;
    if (storyInterval) clearTimeout(storyInterval);
    fill.offsetHeight; // reflow
    fill.style.transition = `width ${duration}ms linear`;
    fill.style.width = '100%';
    storyInterval = setTimeout(() => nextStory(), duration);
}

function nextStory() {
    if (currentStoryIndex < currentStories.length - 1) showStory(currentStoryIndex + 1);
    else closeStoryViewer();
}

function prevStory() {
    showStory(currentStoryIndex > 0 ? currentStoryIndex - 1 : 0);
}

function closeStoryViewer() {
    const viewer = document.getElementById('storyViewer');
    if (viewer) viewer.style.display = 'none';
    const video = document.getElementById('storyVideo');
    if (video) { video.pause(); video.src = ''; }
    if (storyInterval) clearTimeout(storyInterval);
}

// =============================================
// Cart Count
// =============================================
async function updateCartCount() {
    try {
        const response = await fetch('/Profile/GetCartCount');
        const data = await response.json();
        if (data.success) {
            const cartBadge = document.getElementById('cartBadge');
            if (cartBadge) {
                cartBadge.textContent = data.count;
                cartBadge.style.display = data.count > 0 ? 'inline' : 'none';
            }
        }
    } catch (error) { console.error('Error fetching cart count:', error); }
}

// =============================================
// Logout
// =============================================
function logout() {
    if (confirm('Are you sure you want to log out?')) window.location.href = '/Logout';
}

// =============================================
// View Full Profile Image
// =============================================
function viewFullProfileImage(src) {
    const img = document.getElementById('fullProfileImage');
    const modal = document.getElementById('fullProfileImageModal');
    if (img) img.src = src;
    if (modal) modal.style.display = 'flex';
}

function closeFullProfileImage() {
    const modal = document.getElementById('fullProfileImageModal');
    if (modal) modal.style.display = 'none';
}

// =============================================
// Navigate to Profile
// =============================================
function navigateToProfile(userId) {
    window.location.href = `/Profile/Index?userId=${userId}`;
}

// =============================================
// Users List Modal (Followers/Following)
// =============================================
async function openUsersList(type, userId) {
    const modal = document.getElementById('usersModal');
    const title = document.getElementById('usersModalTitle');
    const content = document.getElementById('usersListContent');
    if (!modal || !content) return;

    if (title) title.textContent = type === 'followers' ? 'Followers' : 'Following';
    content.innerHTML = '<div style="text-align:center;padding:20px;color:var(--text-secondary);">Loading...</div>';
    modal.style.display = 'flex';
    document.body.style.overflow = 'hidden';

    try {
        const endpoint = type === 'followers' ? `/Profile/GetFollowers?userId=${userId}` : `/Profile/GetFollowing?userId=${userId}`;
        const response = await fetch(endpoint);
        const data = await response.json();
        const currentViewerId = document.querySelector('meta[name="current-user-id"]')?.content;

        if (data.success) {
            if (!data.users || data.users.length === 0) {
                content.innerHTML = `<div style="text-align:center;padding:20px;color:var(--text-secondary);">No ${type} yet.</div>`;
            } else {
                content.innerHTML = '';
                data.users.forEach(user => {
                    const userEl = document.createElement('div');
                    userEl.className = 'user-item';
                    userEl.style.cssText = 'display:flex;align-items:center;gap:12px;padding:10px 15px;cursor:pointer;';
                    userEl.onclick = (e) => { if (e.target.closest('.list-follow-btn')) return; window.location.href = `/Profile/Index?userId=${user.userId}`; };
                    const btnText = user.isFollowing ? 'Following' : (user.isFollower ? 'Follow Back' : 'Follow');
                    const btnClass = user.isFollowing ? 'list-follow-btn following' : 'list-follow-btn';
                    userEl.innerHTML = `
                        <img src="${user.profileImage || '/images/default-profile.png'}" alt="${user.userName}" style="width:44px;height:44px;border-radius:50%;object-fit:cover;">
                        <div style="flex:1;">
                            <span style="font-weight:700;font-size:14px;display:block;">${user.userName}</span>
                            <span style="color:var(--text-secondary);font-size:13px;">${user.displayName || user.userName}</span>
                        </div>
                        <div>
                            ${(currentViewerId && currentViewerId != user.userId) ? `<button class="${btnClass}" data-is-follower="${user.isFollower}" onclick="event.stopPropagation();toggleFollowInList(${user.userId},this,${userId})">${btnText}</button>` : ''}
                        </div>`;
                    content.appendChild(userEl);
                });
            }
        } else {
            content.innerHTML = '<div style="text-align:center;padding:20px;color:var(--danger);">Failed to load users.</div>';
        }
    } catch (error) {
        console.error('Error:', error);
        content.innerHTML = '<div style="text-align:center;padding:20px;color:var(--danger);">An error occurred.</div>';
    }
}

function closeUsersList() {
    const modal = document.getElementById('usersModal');
    if (modal) modal.style.display = 'none';
    document.body.style.overflow = 'auto';
}

async function toggleFollowInList(targetUserId, btn, profileUserId) {
    const originalText = btn.textContent;
    const currentViewerId = document.querySelector('meta[name="current-user-id"]')?.content;
    btn.disabled = true;
    btn.textContent = '...';
    try {
        const response = await fetch('/Profile/ToggleFollow?targetUserId=' + targetUserId, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' }
        });
        const data = await response.json();
        if (data.success) {
            const isNowFollowing = data.isFollowing;
            btn.textContent = isNowFollowing ? 'Following' : (btn.getAttribute('data-is-follower') === 'true' ? 'Follow Back' : 'Follow');
            btn.classList.toggle('following', isNowFollowing);
            if (profileUserId == targetUserId) {
                const mainFollowBtn = document.getElementById('followBtn');
                if (mainFollowBtn) {
                    mainFollowBtn.textContent = isNowFollowing ? 'Following' : 'Follow';
                    mainFollowBtn.classList.toggle('following', isNowFollowing);
                }
                const followerCountEl = document.getElementById('followerCount');
                if (followerCountEl) followerCountEl.textContent = data.followerCount;
            }
            if (currentViewerId && currentViewerId == profileUserId) {
                const followingCountEl = document.getElementById('followingCount');
                if (followingCountEl) {
                    const cur = parseInt(followingCountEl.textContent.replace(/,/g, '')) || 0;
                    followingCountEl.textContent = isNowFollowing ? cur + 1 : cur - 1;
                }
            }
        } else {
            btn.textContent = originalText;
            alert(data.message || 'Failed to update follow status');
        }
    } catch (error) {
        console.error('Error:', error);
        btn.textContent = originalText;
        alert('An error occurred. Please try again.');
    } finally {
        btn.disabled = false;
    }
}

function downloadFileFromModal() {
    if (!currentPostData) return;
    const url = currentPostData.videoUrl || currentPostData.imageUrl;
    if (url) {
        const a = document.createElement('a');
        a.href = url;
        a.download = currentPostData.title;
        a.target = '_blank';
        a.click();
    }
}

// =============================================
// Global Event Listeners (single, clean set)
// =============================================
document.addEventListener('click', function(e) {
    // Close grid option dropdowns when clicking outside
    if (!e.target.closest('.grid-options-container')) {
        document.querySelectorAll('.grid-options-dropdown').forEach(d => { d.style.display = 'none'; });
    }
    // Close post options modal dropdown when clicking outside
    const postOptsDropdown = document.getElementById('postOptionsMenuDropdown');
    if (postOptsDropdown && postOptsDropdown.style.display === 'block') {
        const container = document.getElementById('postModalOptionsContainer');
        if (container && !container.contains(e.target)) postOptsDropdown.style.display = 'none';
    }
    // Close comment menus
    document.querySelectorAll('.comment-menu').forEach(m => m.classList.remove('show'));
});

document.addEventListener('keydown', function(e) {
    if (e.key === 'Escape') {
        closePostModal();
        closeFullProfileImage();
        closeStoryUpload();
        const menuOverlay = document.getElementById('menuOverlay');
        if (menuOverlay) menuOverlay.style.display = 'none';
        closeStoryViewer();
    }
});
