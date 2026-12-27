import { createAsyncThunk, createSlice } from "@reduxjs/toolkit"
import { isApiSessionCanceled, toErrorMessage } from "../../api/client"
import { statisticsApi } from "../../api/statisticsApi"
import type { RequestStatus, SetStatisticsModel } from "../../types"

interface StatisticsState {
  /** Values come straight from the backend, including the hardest-card ranking. */
  bySet: SetStatisticsModel[]
  status: RequestStatus
  error: string | null
}

const initialState: StatisticsState = {
  bySet: [],
  status: "idle",
  error: null,
}

export const fetchStatisticsAsync = createAsyncThunk<SetStatisticsModel[], void, { rejectValue: string }>(
  "statistics/fetchAll",
  async (_, { rejectWithValue }) => {
    try {
      return await statisticsApi.getStatistics()
    } catch (error) {
      if (isApiSessionCanceled(error)) throw error
      return rejectWithValue(toErrorMessage(error, "errors.loadStatistics"))
    }
  },
)

const statisticsSlice = createSlice({
  name: "statistics",
  initialState,
  reducers: {
    cleanStatisticsSlice(state) {
      state.bySet = []
      state.status = "idle"
      state.error = null
    }
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchStatisticsAsync.pending, (state) => {
        state.status = "loading"
        state.error = null
      })
      .addCase(fetchStatisticsAsync.fulfilled, (state, action) => {
        state.status = "succeeded"
        state.bySet = action.payload
      })
      .addCase(fetchStatisticsAsync.rejected, (state, action) => {
        state.status = "failed"
        state.error = action.payload ?? "errors.loadStatistics"
      })
  },
})

export const { cleanStatisticsSlice } = statisticsSlice.actions
export default statisticsSlice.reducer
