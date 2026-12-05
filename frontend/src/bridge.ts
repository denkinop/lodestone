import type { WeatherCatalog } from './weather'

export interface OfficialFeed<T> {
  items: T[]
  failed: boolean
}

export interface OfficialBanner {
  id: number
  title: string
  image: string | null
  url: string
}

export interface OfficialNews {
  id: number
  title: string
  published: string | null
  announcement: boolean
  url: string
}

export interface OfficialActivity {
  id: number
  name: string
  start: number
  end: number
  color: string | null
  url: string | null
}

export interface VersionStatus {
  revision: string | null
  cached: boolean
  error: string | null
}

export interface VersionProgress {
  bytesRead: number
  totalBytes: number
}

export interface ExdWeatherView {
  version: string
  catalog: WeatherCatalog
}

export interface GameArea {
  id: number
  name: string
}

export interface GameProgress {
  status: string
  number: string | null
  qr: string | null
  canCancel: boolean
}

export interface GameCharacter {
  id: string
  name: string
  area: string
  homeWorld: string
  currentWorld: string
  currentWorldId: number
  race: string | null
  tribe: string | null
  gender: string | null
  birthday: string | null
  deity: string | null
  classJobId: number | null
  level: number | null
  detailError: string | null
  gear: GameGear[]
  portraitRoot: string
  revision: string
}

export interface GameGear {
  slot: string
  label: string
  model: number
  variant: number
  loaded: boolean
  candidates: { id: number; name: string; icon: number; details?: GameItemDetails }[]
  stains: (EquipmentStain | null)[]
  dyeChannels?: number
}

export interface EquipmentStain {
  id: number
  name: string
  color: string | null
}

export interface GameItemDetails {
  category: string
  rarity: number
  itemLevel: number
  equipLevel: number
  jobCategory: string
  physicalDamage: number
  magicalDamage: number
  physicalDefense: number
  magicalDefense: number
  attributes: { name: string; value: number }[]
}

export interface GameResponse {
  selectedIndex: number | null
  accounts: { index: number; name: string }[]
  characters: GameCharacter[]
  error: string | null
  notice: string | null
  current: GameCharacter | null
  currentIndex: number | null
  cached: boolean
}

interface CommunityRole {
  character: string
  area: string
  world: string
}

export interface CommunityStatus {
  state: string
  jobsStatus: string
  jobProfile: (CommunityRole & { levels: Record<string, number> }) | null
  selectedRole: (CommunityRole & { unread: number }) | null
}

export interface SocialPerson { id: string | null; name: string; world: string | null; avatar: string | null }
export interface SocialCompany {
  id: string; name: string; world: string | null; logo: string | null; tag: string | null; description: string | null
  notice: string | null; members: number; activeMembers: number; rank: string | null; grandCompany: string | null; house: string | null
}
export interface SocialPost {
  id: string; author: SocialPerson; time: string | null; title: string | null; body: string
  images: string[]; likes: number; comments: number
}
export interface SocialMention { id: string; sender: SocialPerson; time: string | null; body: string }
interface SocialPage<T> { items: T[]; more: boolean }
export interface SocialResult<T> { data: T | null; error: string | null }

declare global {
  interface Window {
    HybridWebView?: {
      InvokeDotNet<T>(method: string, args: unknown[]): Promise<T>
    }
  }
}

function invokeClient<T>(method: string, args: unknown[] = []) {
  if (!window.HybridWebView) return Promise.reject(new Error('请在掌上艾欧泽亚客户端中打开'))
  return window.HybridWebView.InvokeDotNet<T>(method, args)
}

export const getOfficialBanners = () => invokeClient<OfficialFeed<OfficialBanner>>('GetOfficialBanners')
export const getOfficialNews = () => invokeClient<OfficialFeed<OfficialNews>>('GetOfficialNews')
export const getOfficialCalendar = (month: string) => invokeClient<OfficialFeed<OfficialActivity>>('GetOfficialCalendar', [month])
export const getLobbyVersion = () => invokeClient<number>('GetLobbyVersion')
export const setLobbyVersion = (value: number) => invokeClient<boolean>('SetLobbyVersion', [value])
export const refreshGameVersion = (id: string) => invokeClient<VersionStatus>('RefreshGameVersion', [id])
export const getGameVersionProgress = (id: string) => invokeClient<VersionProgress | null>('GetGameVersionProgress', [id])
export const cancelGameVersion = (id: string) => invokeClient<boolean>('CancelGameVersion', [id])
export const getExdWeather = () => invokeClient<ExdWeatherView>('GetExdWeather')
export const getExdProgress = () => invokeClient<string | null>('GetExdProgress')
export const refreshExd = () => invokeClient<{ data: ExdWeatherView | null; error: string | null }>('RefreshExd')
export const getCurrentGame = () => invokeClient<GameResponse | null>('GetCurrentGame')
export const getGameAreas = (refresh = false) =>
  invokeClient<{ areas: GameArea[]; error: string | null; notice: string | null }>('GetGameAreas', [refresh])
export const getSavedGameArea = () => invokeClient<number | null>('GetSavedGameArea')
export const beginGameLogin = (id: string, mode: 'phone' | 'scan' | 'saved', account: string, areaId: number, remember: boolean) =>
  invokeClient<GameResponse>('BeginGameLogin', [id, mode, account, areaId, remember])
export const selectServiceAccount = (id: string, index: number) =>
  invokeClient<GameResponse>('SelectServiceAccount', [id, index])
export const refreshLobby = (id: string, index: number) => invokeClient<GameResponse>('RefreshLobby', [id, index])
export const chooseGameCharacter = (id: string) => invokeClient<GameResponse>('ChooseGameCharacter', [id])
export const getGameProgress = (id: string) => invokeClient<GameProgress | null>('GetGameProgress', [id])
export const cancelGameOperation = (id: string) => invokeClient<boolean>('CancelGameOperation', [id])
export const signOutGame = () => invokeClient<boolean>('SignOutGame')
export const getCommunityStatus = () => invokeClient<CommunityStatus | null>('GetCommunityStatus')
export const selectCommunityCharacter = (id: string) => invokeClient<string | null>('SelectCommunityCharacter', [id])
export const getSocialFeed = (id: string, choice: 'all' | 'company', page: number) =>
  invokeClient<SocialResult<SocialPage<SocialPost>>>('GetSocialFeed', [id, choice === 'company', page])
export const getSocialFriends = (id: string) => invokeClient<SocialResult<SocialPerson[]>>('GetSocialFriends', [id])
export const getSocialCompany = (id: string) => invokeClient<SocialResult<{ company: SocialCompany | null }>>('GetSocialCompany', [id])
export const getSocialMembers = (id: string) => invokeClient<SocialResult<SocialPerson[]>>('GetSocialMembers', [id])
export const getSocialInbox = (id: string, page: number) => invokeClient<SocialResult<SocialPage<SocialMention>>>('GetSocialInbox', [id, page])
export const getSocialUnread = (id: string) => invokeClient<SocialResult<{ count: number }>>('GetSocialUnread', [id])
export const sendSocialMention = (id: string, person: SocialPerson, body: string) => {
  // HybridWebView transports arguments in an HTTP header on Android.
  const encoded = btoa(Array.from(new TextEncoder().encode(body), byte => String.fromCharCode(byte)).join(''))
  return invokeClient<string | null>('SendSocialMention', [id, person.id, encodeURIComponent(person.name), encoded])
}

export interface MarketItem {
  id: number
  name: string
  icon: number
}

export interface MarketRecentItem {
  item: MarketItem
  lastUploadTime: number
  world: string | null
}

export interface MarketPrice {
  pricePerUnit: number
  quantity: number
  hq: boolean
  worldName: string | null
  timestamp: number | null
}

export interface MarketBoard {
  itemID: number
  lastUploadTime: number
  hasData: boolean
  listings: MarketPrice[]
  recentHistory: MarketPrice[]
}

export interface MarketDataCenter {
  name: string
  region: string
  worlds: { id: number; name: string }[]
}

interface MarketResponse<T> {
  data: T | null
  error: string | null
}

export const getMarketDataCenters = () => invokeClient<MarketResponse<MarketDataCenter[]>>('GetMarketDataCenters')
// HybridWebView sends these arguments in an HTTP header.
export const searchMarketItems = (query: string) =>
  invokeClient<MarketItem[]>('SearchMarketItems', [encodeURIComponent(query)])
export const getRecentMarketItems = (worldId: number, dataCenter: string | null) =>
  invokeClient<MarketResponse<MarketRecentItem[]>>('GetRecentMarketItems', [worldId, dataCenter === null ? null : encodeURIComponent(dataCenter)])
export const getMarketPrices = (worldId: number, dataCenter: string | null, id: number) =>
  invokeClient<MarketResponse<MarketBoard>>('GetMarketPrices', [worldId, dataCenter === null ? null : encodeURIComponent(dataCenter), id])

export interface DatabaseEntry {
  type: string
  id: string
  name: string
  icon: number
  summary: string | null
}

export interface DatabaseDetail {
  entry: DatabaseEntry
  description: string | null
  fields: { label: string; value: string }[]
  links: { label: string; entries: DatabaseEntry[] }[]
  map: DatabaseMapLocation | null
}

export interface DatabaseMapLocation {
  id: number
  name: string
  x: number | null
  y: number | null
}

interface DatabaseResponse<T> {
  data: T | null
  error: string | null
  notice: string | null
}

export const searchGameDatabase = (query: string, type: string) =>
  invokeClient<DatabaseResponse<DatabaseEntry[]>>('SearchGameDatabase', [encodeURIComponent(query), type])
export const getGameDatabaseEntry = (type: string, id: string) =>
  invokeClient<DatabaseResponse<DatabaseDetail>>('GetGameDatabaseEntry', [type, id])

export async function prepareGamePreview(characterId: string, requestId: string) {
  const response = await invokeClient<{
    scene: string | null; textureRoot: string | null; iconRoot: string | null; error: string | null
    full: boolean; portrait: boolean
  }>('PrepareGamePreview', [characterId, requestId])
  if (!response.scene || !response.textureRoot || !response.iconRoot)
    throw new Error(response.error || '此角色没有可用的预览场景')
  return { scene: response.scene, textureRoot: response.textureRoot, iconRoot: response.iconRoot,
    full: response.full, portrait: response.portrait }
}

export const releaseGamePreview = (id: string) => invokeClient<boolean>('ReleaseGamePreview', [id])

export interface WardrobeItem {
  id: number
  name: string
  icon: number
  rarity: number
  itemLevel: number
  equipLevel: number
  jobCategory: string
  covers: string[]
}

export interface WardrobeChange {
  slot: string
  itemId?: number
  name?: string
  stain1?: number
  stain2?: number
}

// HybridWebView also sends these arguments in an HTTP header.
export const searchWardrobe = (slot: string, query: string, page: number) =>
  invokeClient<{ items: WardrobeItem[]; more: boolean }>('SearchWardrobe', [slot, encodeURIComponent(query), page])

export const getWardrobeDyes = () => invokeClient<EquipmentStain[]>('GetWardrobeDyes')

export async function prepareWardrobePreview(characterId: string, requestId: string, changes: readonly WardrobeChange[]) {
  const response = await invokeClient<{
    scene: string | null; textureRoot: string | null; coveredSlots: Record<string, string> | null
    appliedSlots: string[] | null; error: string | null
  }>('PrepareWardrobePreview', [characterId, requestId,
    JSON.stringify(changes.map(({ slot, itemId, stain1, stain2 }) => ({ slot, itemId, stain1, stain2 })))])
  if (!response.scene || !response.textureRoot)
    throw new Error(response.error || '无法加载试穿预览')
  return { scene: response.scene, textureRoot: response.textureRoot,
    coveredSlots: response.coveredSlots ?? {}, appliedSlots: response.appliedSlots ?? [] }
}

export const releaseWardrobePreview = (id: string) => invokeClient<boolean>('ReleaseWardrobePreview', [id])
export const androidClient = /\bAndroid\b/.test(navigator.userAgent)

export const saveGamePortrait = (id: string, mode: 'full' | 'portrait', png: string) =>
  androidClient ? transferPortrait(png, id, mode, '') : invokeClient<boolean>('SaveGamePortrait', [id, mode, png])

export const exportAndroidPortrait = (name: string, png: string) => {
  const fileName = name.replace(/[\\/\u0000-\u001f\u007f]/g, '_')
  return transferPortrait(png, '', '', encodeURIComponent(fileName))
}

async function transferPortrait(png: string, requestId: string, mode: string, encodedFileName: string) {
  const id = crypto.randomUUID()
  // Android's HybridWebView carries bridge arguments in a request header.
  const chunkSize = 64 * 1024
  try {
    for (let offset = 0; offset < png.length; offset += chunkSize) {
      if (!await invokeClient<boolean>('AppendPortraitChunk', [id, offset, png.slice(offset, offset + chunkSize)]))
        return false
    }
    return await invokeClient<boolean>('CompletePortraitTransfer', [id, requestId, mode, encodedFileName])
  } finally {
    await invokeClient<boolean>('CancelPortraitTransfer', [id]).catch(() => {})
  }
}
