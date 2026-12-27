import { ColorSchemeName, StoredTrainingProgress } from "@/types";

export class AppStorage {
  private static readonly SESSION_KEY = "flashcard-trainer.session";
  /** Earlier versions kept the access token here. */
  private static readonly OLD_TOKEN_KEY = "flashcard-trainer.token";
  private static readonly TRAINING_KEY = "flashcard-trainer.training";
  private static readonly SCHEME_STORAGE_KEY = "flashcard-trainer.colorScheme";

  /**
   * Whether the user has signed in here and not signed out.
   * The access token is in a cookie that scripts cannot read, so this only tells if asking the server makes sense.
   */
  static hasSession(): boolean {
    return window.localStorage.getItem(this.SESSION_KEY) !== null;
  }

  static setHasSession(hasSession: boolean): void {
    if (hasSession) {
      window.localStorage.setItem(this.SESSION_KEY, "1");
    } else {
      window.localStorage.removeItem(this.SESSION_KEY);
    }
  }

  static removeOldToken(): void {
    window.localStorage.removeItem(this.OLD_TOKEN_KEY);
  }

  static cacheScheme(scheme: ColorSchemeName): void {
    window.localStorage.setItem(this.SCHEME_STORAGE_KEY, scheme);
  }

  static getScheme(): string | null {
    return window.localStorage.getItem(this.SCHEME_STORAGE_KEY);
  }

  static getTrainingProgress(): StoredTrainingProgress | null {
    const raw = window.localStorage.getItem(this.TRAINING_KEY);
    if (!raw) return null;

    try {
      const progress = JSON.parse(raw) as StoredTrainingProgress;
      // Progress saved before ids became strings points to a set that no longer exists.
      return typeof progress?.setId === "string" ? progress : null;
    } catch {
      return null;
    }
  }

  static setTrainingProgressNoException(progress: StoredTrainingProgress): void {
    try {
      window.localStorage.setItem(this.TRAINING_KEY, JSON.stringify(progress));
    } catch {
      // The storage can be full or blocked. Only a page refresh would lose the progress then.
    }
  }

  static clearTrainingProgress(): void {
    window.localStorage.removeItem(this.TRAINING_KEY);
  }
}
