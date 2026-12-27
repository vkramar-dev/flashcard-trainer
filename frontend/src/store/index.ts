import { configureStore, isRejected, type Middleware } from "@reduxjs/toolkit"
import authReducer from "../features/auth/authSlice"
import setsReducer from "../features/sets/setsSlice"
import settingsReducer from "../features/settings/settingsSlice"
import statisticsReducer from "../features/statistics/statisticsSlice"
import trainingReducer from "../features/training/trainingSlice"

const ignoreCanceledSessionRequests: Middleware = () => (next) => (action) => {
  // RTK serializes a thrown Axios cancel and keeps the standard ERR_CANCELED code.
  if (isRejected(action) && action.error.code === "ERR_CANCELED") {
    return action
  }

  return next(action)
}

export const store = configureStore({
  reducer: {
    auth: authReducer,
    sets: setsReducer,
    training: trainingReducer,
    statistics: statisticsReducer,
    settings: settingsReducer,
  },
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware().concat(ignoreCanceledSessionRequests),
})

export type RootState = ReturnType<typeof store.getState>
export type AppDispatch = typeof store.dispatch
