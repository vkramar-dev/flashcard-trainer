import { cleanSetsSlice } from "../sets/setsSlice"
import { cleanSettingsSlice } from "../settings/settingsSlice"
import { cleanStatisticsSlice } from "../statistics/statisticsSlice"
import { cleanTrainingSlice } from "../training/trainingSlice"
import type { AppDispatch } from "../../store"
import { AppStorage } from "../../utils/AppStorage"
import { signOut } from "./authSlice"

/** Removes everything that belongs to the user from the page, after signing out or deleting the account. */
export function endSession(dispatch: AppDispatch): void {
  AppStorage.clearTrainingProgress()
  dispatch(signOut())
  dispatch(cleanTrainingSlice())
  dispatch(cleanSettingsSlice())
  dispatch(cleanStatisticsSlice())
  dispatch(cleanSetsSlice())
}
