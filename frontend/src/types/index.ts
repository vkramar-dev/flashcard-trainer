/** Types mirroring the REST API contract. */

export interface AuthResponseModel {
  email: string
}

export interface AuthModel {
  email: string
  password: string
}

export interface RegisterModel {
  email: string
  password: string
  code: string
}

export interface SendRegistrationCodeResponse {
  codeExpAt: string
}

export interface RegistrationFailure {
  code: string
  message: string
  attemptsRemaining: number | null
}

export interface CardData {
  id: string
  front: string
  back: string
}

export interface FullSetModel {
  id: string
  name: string
  shuffle: boolean
  totalCards: number
  learntCards: number
  created: string
  modified: string
  lastTrained: string | null
}

export interface SetDetail extends FullSetModel {
  cards: CardData[]
}

export interface CardModel {
  id: string | null
  front: string
  back: string
}

export interface SetWithCardsModel {
  id: string | null
  name: string
  cards: CardModel[]
}

export type ImportMode = "append" | "replace"

export interface ImportPayload {
  setId: string
  mode: ImportMode
  cards: Array<{ front: string; back: string }>
}

export interface ImportResultModel {
  imported: number
  set: SetDetail
}

export interface ExportDataModel {
  name: string
  cards: Array<{ front: string; back: string }>
}

export interface FullCardModel {
  id: string
  front: string
  back: string
  unknownCount: number
  shownCount: number
}

export type TrainingRoundMode = "normal" | "repeat"

export interface StoredTrainingProgress {
  userName: string
  setId: string
  cards: CardData[]
  currentIndex: number
  /** "Don't know" card ids from this round. Omitted by sessions saved before repeat training. */
  mistakeIds?: string[]
  mode?: TrainingRoundMode
  finished?: boolean
}

export interface SetStatisticsModel {
  setId: string
  setName: string
  totalCards: number
  learntCards: number
  totalCardsShown: number
  hardestCards: FullCardModel[]
}

export interface SettingsModel {
  colorScheme: string
  hideKnownCards: boolean
  maxCardsPerTrainingSession: number
}

export interface StorageUsageModel {
  usedCharacters: number
  characterLimit: number
}

export interface AppStateModel {
  sets: FullSetModel[]
  userName: string
  settings: SettingsModel
  storage: StorageUsageModel
}

export type ColorSchemeName = "coastal" | "porcelain" | "mist" | "slate" | "espresso" | "graphite" | "indigo" | "midnight" | "forest"

export type RequestStatus = "idle" | "loading" | "succeeded" | "failed"

export type CardSide = "front" | "back"
