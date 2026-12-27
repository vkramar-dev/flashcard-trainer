import { apiClient } from "./client"
import type { CardModel, CardSide, ExportDataModel, ImportPayload, ImportResultModel, SetWithCardsModel, FullSetModel } from "../types"

export const setsApi = {
  async fetchAll(): Promise<FullSetModel[]> {
    const { data } = await apiClient.get<FullSetModel[]>("/sets/sets")
    return data
  },

  async fetchOne(setId: string): Promise<SetWithCardsModel> {
    const { data } = await apiClient.get<SetWithCardsModel>("/sets/set-with-cards", { params: { setId } })
    return data
  },

  async create(set: SetWithCardsModel): Promise<FullSetModel> {
    const { data } = await apiClient.post<FullSetModel>("/sets/create-or-update", set)
    return data
  },

  async delete(setId: string): Promise<void> {
    await apiClient.delete(`/sets/${setId}`)
  },

  async importCards({ setId, mode, cards }: ImportPayload): Promise<ImportResultModel> {
    const { data } = await apiClient.post<ImportResultModel>(
      `/sets/${setId}/import`, { append: mode === "append", cards })
    return data
  },

  async updateCardSide(cardId: string, side: CardSide, text: string): Promise<CardModel> {
    const { data } = await apiClient.patch<CardModel>(`/sets/cards/${cardId}`, {
      isFrontSide: side === "front",
      text,
    })
    return data
  },

  async exportSet(setId: string): Promise<ExportDataModel> {
    const { data } = await apiClient.get<ExportDataModel>(`/sets/${setId}/export`)
    return data
  },
}
