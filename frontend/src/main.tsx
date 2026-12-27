import { createRoot } from "react-dom/client";
import { Provider } from "react-redux";
import { BrowserRouter } from "react-router-dom";
import "./i18n";
import App from "./App";
import { store } from "./store";
import { ThemedApp } from "./theme/ThemedApp";

const container = document.getElementById("root");
if (!container) throw new Error("Root container not found");

createRoot(container).render(
  <Provider store={store}>
    <ThemedApp>
      {/* With transitions, React 18 can lose an update that comes while a new page is rendering.
          In Safari's engine a closed dialog then stayed on the page, invisible, and took all clicks. */}
      <BrowserRouter useTransitions={false}>
        <App />
      </BrowserRouter>
    </ThemedApp>
  </Provider>,
);
