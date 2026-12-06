<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import {
  getSocialCompany, getSocialFeed, getSocialFriends, getSocialInbox, getSocialMembers, sendSocialMention,
  type SocialCompany, type SocialMention, type SocialPerson, type SocialPost, type SocialResult,
} from './bridge'
import PageHeading from './PageHeading.vue'
import SocialAvatar from './SocialAvatar.vue'
import SocialPeopleList from './SocialPeopleList.vue'
import UiIcon from './UiIcon.vue'

const props = defineProps<{ characterId: string; unread: number }>()
const emit = defineEmits<{ 'refresh-unread': [] }>()
type LoadState<T> = { data: T | null; busy: boolean; error: string }
const friends = reactive<LoadState<SocialPerson[]>>({ data: null, busy: false, error: '' })
const company = reactive<LoadState<{ company: SocialCompany | null }>>({ data: null, busy: false, error: '' })
const members = reactive<LoadState<SocialPerson[]>>({ data: null, busy: false, error: '' })
const showSidebar = ref(false)
const filter = ref<'all' | 'company'>('all')
const posts = ref<SocialPost[]>([])
const feedState = reactive({ page: 0, more: false, busy: false, error: '', reset: false })
const mentions = ref<SocialMention[]>([])
const inboxState = reactive({ page: 0, more: false, busy: false, error: '', reset: false })
const membersDialog = ref<HTMLDialogElement>()
const messageDialog = ref<HTMLDialogElement>()
const inboxDialog = ref<HTMLDialogElement>()
const imageDialog = ref<HTMLDialogElement>()
const recipient = ref<SocialPerson>()
const message = ref('')
const sendError = ref('')
const sending = ref(false)
const notice = ref('')
const preview = ref('')
const logoFailed = ref(false)
const page = ref<HTMLElement>()
const scrolled = ref(false)
let feedVersion = 0

const guild = computed(() => company.data?.company)
const companyFacts = computed(() => guild.value ? [
  ['部队成员', guild.value.members + ' 人'], ['活跃成员', guild.value.activeMembers + ' 人'],
  ['部队等级', guild.value.rank], ['所属大国防联军', guild.value.grandCompany], ['部队房屋', guild.value.house],
].filter(([, value]) => value) : [])
watch(() => guild.value?.logo, () => { logoFailed.value = false })

async function readSection<T>(state: LoadState<T>, request: () => Promise<SocialResult<T>>, fallback: string) {
  if (state.busy) return
  state.busy = true
  state.error = ''
  try {
    const result = await request()
    if (result.data === null) state.error = result.error ?? fallback
    else state.data = result.data
  } catch {
    state.error = fallback
  } finally {
    state.busy = false
  }
}

const readFriends = () => readSection(friends, () => getSocialFriends(props.characterId), '无法读取好友列表。')
const readCompany = () => readSection(company, () => getSocialCompany(props.characterId), '无法读取部队信息。')
const readMembers = () => readSection(members, () => getSocialMembers(props.characterId), '无法读取部队成员。')

async function readFeed(reset = false) {
  if (feedState.busy && !reset) return
  const version = ++feedVersion
  const page = reset ? 1 : feedState.page + 1
  feedState.busy = true
  feedState.error = ''
  feedState.reset = reset
  try {
    const result = await getSocialFeed(props.characterId, filter.value, page)
    if (version !== feedVersion) return
    if (!result.data) feedState.error = result.error ?? '无法读取石之家动态。'
    else {
      const existing = new Set(reset ? [] : posts.value.map(post => post.id))
      const items = result.data.items.filter(post => !existing.has(post.id))
      posts.value = reset ? items : [...posts.value, ...items]
      feedState.page = page
      feedState.more = result.data.more
    }
  } catch {
    if (version === feedVersion) feedState.error = '无法读取石之家动态。'
  } finally {
    if (version === feedVersion) feedState.busy = false
  }
}

function selectFeed(choice: typeof filter.value) {
  if (choice === filter.value) return
  filter.value = choice
  posts.value = []
  feedState.page = 0
  feedState.more = false
  void readFeed(true)
}

function readPage() {
  void readFeed(true)
  void readFriends()
  void readCompany()
}

function refreshPage() {
  readPage()
  emit('refresh-unread')
}

async function readInbox(reset = false) {
  if (inboxState.busy) return
  const page = reset ? 1 : inboxState.page + 1
  inboxState.busy = true
  inboxState.error = ''
  inboxState.reset = reset
  try {
    const result = await getSocialInbox(props.characterId, page)
    if (!result.data) inboxState.error = result.error ?? '无法读取消息。'
    else {
      const existing = new Set(reset ? [] : mentions.value.map(mention => mention.id))
      const items = result.data.items.filter(mention => !existing.has(mention.id))
      mentions.value = reset ? items : [...mentions.value, ...items]
      inboxState.page = page
      inboxState.more = result.data.more
      emit('refresh-unread')
    }
  } catch {
    inboxState.error = '无法读取消息。'
  } finally {
    inboxState.busy = false
  }
}

function openMembers() {
  membersDialog.value?.showModal()
  void readMembers()
}

function openInbox() {
  inboxDialog.value?.showModal()
  void readInbox(true)
}

function compose(person: SocialPerson) {
  if (!person.id || sending.value) return
  recipient.value = person
  message.value = ''
  sendError.value = ''
  messageDialog.value?.showModal()
}

async function submitMessage() {
  const person = recipient.value
  const body = message.value.trim()
  if (!person?.id || !body || sending.value) return
  sending.value = true
  sendError.value = ''
  notice.value = ''
  try {
    const error = await sendSocialMention(props.characterId, person, body)
    if (error) sendError.value = error
    else {
      notice.value = '消息已通过石之家动态发送。'
      messageDialog.value?.close()
      if (filter.value === 'all') void readFeed(true)
    }
  } catch {
    sendError.value = '未能确认消息发送结果，请先在石之家检查动态。'
  } finally {
    sending.value = false
  }
}

function openImage(source: string) {
  preview.value = source
  imageDialog.value?.showModal()
}

function timeLabel(value: string | null) {
  return value?.replace('T', ' ').replace(/:\d\d(?:\.\d+)?(?:Z|[+-]\d\d:\d\d)?$/, '') ?? ''
}

function updateScrollPosition() {
  scrolled.value = window.scrollY > 0
}

function scrollToTop() {
  page.value?.focus({ preventScroll: true })
  const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
  window.scrollTo({ top: 0, behavior: reduceMotion ? 'instant' : 'smooth' })
}

onMounted(() => {
  readPage()
  updateScrollPosition()
  window.addEventListener('scroll', updateScrollPosition, { passive: true })
})
onBeforeUnmount(() => window.removeEventListener('scroll', updateScrollPosition))
</script>

<template>
  <main ref="page" class="social-page" tabindex="-1">
    <PageHeading title="社交">
      <button class="secondary mobile-switch" type="button" aria-controls="social-sidebar"
        :aria-pressed="showSidebar" @click="showSidebar = !showSidebar">
        <UiIcon :name="showSidebar ? 'news' : 'users'" :size="17" />{{ showSidebar ? '石之家动态' : '好友与部队' }}
      </button>
    </PageHeading>
    <p v-if="notice" class="paper social-status" role="status">{{ notice }}</p>
    <div class="social-layout" :class="{ 'show-sidebar': showSidebar }">
      <section class="social-feed" aria-labelledby="social-feed-title">
        <header class="paper section-top feed-toolbar">
          <div class="section-heading">
            <span class="section-icon"><UiIcon name="news" :size="18" /></span><h2 id="social-feed-title">石之家动态</h2>
          </div>
          <div class="segmented-control feed-filter" role="group" aria-label="动态筛选">
            <button type="button" :aria-pressed="filter === 'all'" @click="selectFeed('all')">全部</button>
            <button type="button" :aria-pressed="filter === 'company'" @click="selectFeed('company')">部队</button>
          </div>
          <button class="secondary" type="button" :disabled="feedState.busy" @click="refreshPage">
            <UiIcon name="refresh" :size="16" />刷新
          </button>
        </header>
        <article v-for="post in posts" :key="post.id" class="paper feed-card">
          <header class="author">
            <SocialAvatar :person="post.author" />
            <div><strong>{{ post.author.name }}</strong>
              <p class="social-meta">{{ [post.author.world, timeLabel(post.time)].filter(Boolean).join(' · ') }}</p>
            </div>
          </header>
          <h3 v-if="post.title">{{ post.title }}</h3>
          <p v-if="post.body" class="social-body">{{ post.body }}</p>
          <div v-if="post.images.length" class="post-images" :class="{ 'single-image': post.images.length === 1 }">
            <button v-for="(source, index) in post.images" :key="source" type="button" aria-haspopup="dialog"
              :aria-label="'查看图片 ' + (index + 1)" @click="openImage(source)">
              <img :src="source" alt="" loading="lazy" referrerpolicy="no-referrer">
            </button>
          </div>
          <footer class="post-stats">
            <span :aria-label="'点赞 ' + post.likes"><UiIcon name="heart" :size="16" />{{ post.likes }}</span>
            <span :aria-label="'评论 ' + post.comments"><UiIcon name="message" :size="16" />{{ post.comments }}</span>
          </footer>
        </article>
        <div v-if="feedState.error" class="paper social-status" role="status">
          {{ feedState.error }}
          <button class="secondary" type="button" @click="readFeed(feedState.reset)">重试</button>
        </div>
        <p v-else-if="!posts.length" class="paper social-status" role="status">{{ feedState.busy ? '正在读取动态…'
          : filter === 'company' && company.data && !guild ? '当前角色没有加入部队。' : '暂无动态。' }}</p>
        <button v-else-if="feedState.more" class="secondary load-more" type="button" :disabled="feedState.busy" @click="readFeed()">
          {{ feedState.busy ? '正在读取…' : '加载更多' }}
        </button>
      </section>

      <aside id="social-sidebar" class="social-sidebar" aria-label="好友与部队">
        <section class="paper side-card" aria-labelledby="social-friends-title">
          <header class="section-top">
            <div class="section-heading"><span class="section-icon"><UiIcon name="users" :size="18" /></span>
              <h2 id="social-friends-title">好友列表</h2>
            </div>
            <span v-if="friends.data" class="social-meta count">{{ friends.data.length }} 位好友</span>
          </header>
          <div v-if="friends.error" class="social-status inline-status" role="status">
            {{ friends.error }}<button class="secondary" type="button" @click="readFriends">重试</button>
          </div>
          <SocialPeopleList v-if="friends.data" :people="friends.data" search-label="搜索好友" pagination-label="好友分页" @select="compose" />
          <p v-else-if="friends.busy" class="social-meta" role="status">正在读取好友…</p>
        </section>
        <section class="paper side-card" aria-labelledby="social-company-title">
          <header class="section-top">
            <div class="section-heading"><span class="section-icon violet"><UiIcon name="shield" :size="18" /></span>
              <h2 id="social-company-title">部队信息</h2>
            </div>
          </header>
          <div v-if="company.error" class="social-status inline-status" role="status">
            {{ company.error }}<button class="secondary" type="button" @click="readCompany">重试</button>
          </div>
          <template v-if="guild">
            <div class="company-profile">
              <span class="company-logo">
                <img v-if="guild.logo && !logoFailed" :src="guild.logo" alt="" loading="lazy" referrerpolicy="no-referrer" @error="logoFailed = true">
                <UiIcon v-else name="shield" :size="24" />
              </span>
              <div>
                <h3>{{ guild.name }}</h3>
                <p v-if="guild.tag || guild.world" class="social-meta">
                  <span v-if="guild.tag">〈{{ guild.tag }}〉</span>{{ guild.world }}
                </p>
                <p v-if="guild.description" class="social-meta company-description">{{ guild.description }}</p>
              </div>
            </div>
            <dl class="company-facts">
              <div v-for="[label, value] in companyFacts" :key="label ?? ''"><dt>{{ label }}</dt><dd>{{ value }}</dd></div>
            </dl>
            <section v-if="guild.notice" class="company-board" aria-label="部队通知">
              <h3>部队通知</h3>
              <p class="social-body">{{ guild.notice }}</p>
            </section>
            <button class="secondary members-action" type="button" aria-haspopup="dialog" @click="openMembers">部队成员</button>
          </template>
          <p v-else-if="!company.error" class="social-meta" role="status">{{ company.busy ? '正在读取部队…' : '当前角色没有加入部队。' }}</p>
        </section>
      </aside>
    </div>

    <div class="social-actions">
      <button v-if="scrolled" class="secondary" type="button" @click="scrollToTop">
        <UiIcon name="up" :size="18" />回到顶部
      </button>
      <button class="primary message-launcher" type="button" aria-haspopup="dialog" aria-controls="social-inbox"
        :aria-label="unread ? '消息，' + unread + ' 条未读' : '消息'" @click="openInbox">
        <UiIcon name="message" :size="19" />消息
        <span v-if="unread" class="message-badge" aria-hidden="true">{{ unread > 99 ? '99+' : unread }}</span>
      </button>
    </div>

    <dialog ref="membersDialog" class="social-dialog" aria-labelledby="social-members-title" @click.self="membersDialog?.close()">
      <div class="dialog-content">
        <header class="section-top dialog-header">
          <div class="section-heading"><span class="section-icon violet"><UiIcon name="users" :size="18" /></span>
            <h2 id="social-members-title">部队成员</h2>
          </div>
          <span v-if="members.data" class="social-meta count">{{ members.data.length }} 位成员</span>
          <button class="dialog-close" type="button" aria-label="关闭部队成员" autofocus @click="membersDialog?.close()">
            <UiIcon name="close" :size="19" />
          </button>
        </header>
        <div v-if="members.error" class="social-status inline-status" role="status">
          {{ members.error }}<button class="secondary" type="button" @click="readMembers">重试</button>
        </div>
        <SocialPeopleList v-if="members.data" :people="members.data" search-label="搜索部队成员" pagination-label="部队成员分页" @select="compose" />
        <p v-else-if="members.busy" class="social-meta" role="status">正在读取部队成员…</p>
      </div>
    </dialog>

    <dialog id="social-inbox" ref="inboxDialog" class="social-dialog inbox-dialog" aria-labelledby="social-inbox-title" @click.self="inboxDialog?.close()">
      <div class="dialog-content">
        <header class="section-top dialog-header">
          <div class="section-heading"><span class="section-icon"><UiIcon name="message" :size="18" /></span><h2 id="social-inbox-title">消息</h2></div>
          <span v-if="unread" class="social-meta count">{{ unread }} 条未读</span>
          <button class="dialog-close" type="button" aria-label="关闭消息" autofocus @click="inboxDialog?.close()">
            <UiIcon name="close" :size="19" />
          </button>
        </header>
        <div v-if="inboxState.error" class="social-status inline-status" role="status">
          {{ inboxState.error }}<button class="secondary" type="button" @click="readInbox(inboxState.reset)">重试</button>
        </div>
        <article v-for="mention in mentions" :key="mention.id" class="inbox-item">
          <header class="author">
            <SocialAvatar :person="mention.sender" />
            <div><strong>{{ mention.sender.name }}</strong>
              <p class="social-meta">{{ [mention.sender.world, timeLabel(mention.time)].filter(Boolean).join(' · ') }}</p>
            </div>
            <button v-if="mention.sender.id" class="secondary count" type="button" aria-haspopup="dialog" @click="compose(mention.sender)">回复</button>
          </header>
          <p v-if="mention.body" class="social-body">{{ mention.body }}</p>
        </article>
        <p v-if="!mentions.length && !inboxState.error" class="social-meta" role="status">{{ inboxState.busy ? '正在读取消息…' : '暂无消息。' }}</p>
        <button v-if="inboxState.more" class="secondary load-more" type="button" :disabled="inboxState.busy" @click="readInbox()">
          {{ inboxState.busy ? '正在读取…' : '加载更多' }}
        </button>
      </div>
    </dialog>

    <dialog ref="messageDialog" class="social-dialog inbox-dialog" aria-labelledby="social-message-title"
      aria-describedby="social-message-notice" @cancel="sending && $event.preventDefault()">
      <form class="dialog-content" @submit.prevent="submitMessage">
        <header class="section-top dialog-header">
          <div class="section-heading">
            <span class="section-icon"><UiIcon name="message" :size="18" /></span><h2 id="social-message-title">发消息</h2>
          </div>
          <button class="dialog-close count" type="button" aria-label="关闭发消息" :disabled="sending" @click="messageDialog?.close()">
            <UiIcon name="close" :size="19" />
          </button>
        </header>
        <div v-if="recipient" class="author">
          <SocialAvatar :person="recipient" />
          <div><strong>{{ recipient.name }}</strong><p class="social-meta">{{ recipient.world }}</p></div>
        </div>
        <p id="social-message-notice" class="audience-notice">消息会发布为石之家动态并通知对方，其他人也能看到。</p>
        <textarea v-model="message" aria-label="消息正文" placeholder="输入消息" rows="4" maxlength="500" :disabled="sending" autofocus />
        <p v-if="sendError" class="send-error" role="alert">{{ sendError }}</p>
        <footer class="dialog-actions">
          <small class="social-meta">{{ message.length }} / 500</small>
          <button class="secondary" type="button" :disabled="sending" @click="messageDialog?.close()">取消</button>
          <button class="primary" type="submit" :disabled="sending || !message.trim()">{{ sending ? '正在发送…' : '发送' }}</button>
        </footer>
      </form>
    </dialog>

    <dialog ref="imageDialog" class="social-dialog image-dialog" aria-label="动态图片" @click.self="imageDialog?.close()">
      <div class="dialog-content">
        <button class="dialog-close" type="button" aria-label="关闭图片" autofocus @click="imageDialog?.close()"><UiIcon name="close" /></button>
        <img v-if="preview" :src="preview" alt="动态图片" referrerpolicy="no-referrer">
      </div>
    </dialog>
  </main>
</template>

<style scoped src="./social.css"></style>
