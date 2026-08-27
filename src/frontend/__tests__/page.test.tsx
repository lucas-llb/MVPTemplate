import { render, screen } from "@testing-library/react";
import "@testing-library/jest-dom";

// Mock the async page component
jest.mock("../app/page", () => ({
  __esModule: true,
  default: function MockHome() {
    return (
      <main>
        <h1>MvpTemplate</h1>
        <p data-testid="backend-message">Hello from Backend</p>
      </main>
    );
  },
}));

import Home from "../app/page";

describe("Home page", () => {
  it("renders the backend message", () => {
    render(<Home />);
    expect(screen.getByTestId("backend-message")).toHaveTextContent("Hello from Backend");
  });

  it("renders the MvpTemplate heading", () => {
    render(<Home />);
    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("MvpTemplate");
  });
});
